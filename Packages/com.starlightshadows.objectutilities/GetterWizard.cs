using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using SLS.ObjectUtilities;
using SLS.Singletons;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

#if ADDRESSABLES_INSTALLED
using UnityEngine.AddressableAssets;
#endif

namespace SLS.ObjectUtilities
{
    /// <summary>
    /// A "Wizard", for lack of a better term, for getting <see cref="UnityEngine.Object"/>s of various types in various contexts.
    /// </summary>
    public class GetterWizard
    {
        #region Data
        /// <summary>
        /// The target type trying to be acquired.
        /// </summary>
        public Type TargetType;

        public ObjectDomains TargetDomain;
        public ObjectDomains ContextDomain;

        public string OverrideFull
        {
            get => OverrideString;
            set
            {
                if (value.Contains("method:"))
                {
                    OverrideString = value.Replace("method:", "");
                    OverrideType = GetterOverrides.Method;
                    return;
                }
                if (value.Contains("child:"))
                {
                    OverrideString = value.Replace("child:", "");
                    OverrideType = GetterOverrides.Child;
                    return;
                }
                if (value.Contains("search:"))
                {
                    OverrideString = value.Replace("search:", "");
                    OverrideType = GetterOverrides.Search;
                    return;
                }
                if (value.Contains("resources:"))
                {
                    OverrideString = value.Replace("resources:", "");
                    OverrideType = GetterOverrides.Resource;
                    return;
                }
#if ADDRESSABLES_INSTALLED
                if (value.Contains("addressable:"))
                {
                    OverrideString = value.Replace("addressable:", "");
                    OverrideType = GetterOverrides.Addressable;
                    return;
                }
#endif
                if (value.Contains("project:"))
                {
                    OverrideString = value.Replace("project:", "");
                    OverrideType = GetterOverrides.Project;
                    return;
                }
                throw new Exception("Invalid Override Definition");
            }
        }
        public string OverrideString;
        public GetterOverrides OverrideType;
        public object[] MethodArguments;
        public GetButtonAttribute.AddBehavior AddBehavior;
        public bool TargetIsAsset => TargetType != null && (Domain == ObjectDomains.Asset ||
            Domain == ObjectDomains.ScriptableObject || Domain == ObjectDomains.Prefab ||
            TargetType.IsAssignableTo<ScriptableObject>() || TargetType.IsAssignableTo<Prefab>());
        public bool TargetIsInterface => TargetType != null && (TargetType.IsInterface ||
            (TargetType.IsAssignableTo(typeof(Prefab<>)) && TargetType.GetGenericArguments(typeof(Prefab<>))[0].IsInterface));
        public bool TargetIsPrefab => Domain == ObjectDomains.Prefab ||
            (TargetType != null && TargetType.IsAssignableTo<Prefab>());
        public bool HasOverride => OverrideType != GetterOverrides.Default;
        public bool IsGlobalAsset => TargetType != null && TargetType.IsAssignableTo(typeof(GlobalAsset<>));
        public bool IsAssetContext => ContextDomain is ObjectDomains.Asset or ObjectDomains.Prefab or ObjectDomains.ScriptableObject;


        /// <summary>
        /// Returns: Whether this Wizard is valid for use in the current context
        /// </summary>
        public bool Valid
        {
            get
            {
                if (TargetType == null || (!TargetType.IsAssignableTo<UnityEngine.Object>() && !TargetType.IsAssignableTo<Prefab>() && !TargetType.IsInterface)) return false;

                if (IsGlobalAsset) return true;

                if (OverrideType == GetterOverrides.Method) return true;

                if (OverrideType == GetterOverrides.Project)
                {
#if UNITY_EDITOR
                    if (Application.isPlaying) return false;
#else
                    return false;
#endif
                }

                if (IsAssetContext && !TargetIsAsset && !TargetIsInterface) return false;
                if (OverrideType == GetterOverrides.Child && (IsAssetContext || TargetIsAsset)) return false;

                if (!TargetIsAsset && !TargetIsInterface &&
                    (OverrideType == GetterOverrides.Project || OverrideType == GetterOverrides.Resource
#if ADDRESSABLES_INSTALLED
                    || OverrideType == GetterOverrides.Addressable
#endif
                    )) return false;

                return true;
            }
        }

        #endregion

        #region Construction
        public GetterWizard() { }
        public GetterWizard(Type targetType) => TargetType = targetType;
        public GetterWizard(IObjectWrapper wrapper)
        {
            if (wrapper == null) throw new ArgumentNullException(nameof(wrapper));
            Domain = ObjectDomain.ValidateDomain(wrapper.Domain);
            TargetType = IObjectWrapper.ValidateTargetType(wrapper.TargetType);
        }
        public static GetterWizard New<T>() => new(typeof(T));
        public static GetterWizard New(IObjectWrapper wrapper) => new(wrapper);
        public static GetterWizard NewSceneObject<T>() where T : UnityEngine.Object => new(typeof(T));
        public static GetterWizard NewAsset<T>() => new(typeof(T));
        public static GetterWizard NewInterface<T>() => new(typeof(T));
        public static GetterWizard NewPrefab<T>() where T : Prefab => new(typeof(T));
        public GetterWizard Override(string value)
        {
            OverrideFull = value;
            return this;
        }
        public GetterWizard Override(GetterOverrides type, string value)
        {
            OverrideType = type;
            OverrideString = value;
            return this;
        }
        public GetterWizard AssetContext(bool value = true)
        {
            IsAssetContext = value;
            return this;
        }
        public GetterWizard DomainContext(ObjectDomains domain)
        {
            Domain = ObjectDomain.ValidateDomain(domain);
            return this;
        }
        #endregion

        #region Usage

        public bool Get(Component context, out UnityEngine.Object result)
        {
            if (IsAssetContext) throw new InvalidOperationException();
            if (context == null) throw new ArgumentNullException(nameof(context));
            Type findType = FindType;

            if (OverrideType == GetterOverrides.Method)
            {
                result = InvokeMethod(context, findType);
                return result != null;
            }

            if (OverrideType == GetterOverrides.Default)
            {
                if (IsGlobalAsset && TryGetGlobalAsset(out result)) return result != null;

                if (TargetIsInterface)
                {
                    result = context.GetComponent(findType);
                    if (result != null) return true;
                    result = FindInterfaceInChildren(context.transform, findType);
                    if (result != null) return true;
                    result = FindFirstLoaded(findType, null);
                    return result != null;
                }
                if (TargetIsAsset)
                {
                    result = FindFirstLoaded(findType, null);
                    return result != null;
                }
                result = GetFromGameObject(context.gameObject, findType, AddBehavior != GetButtonAttribute.AddBehavior.DontAdd);
                return result != null;
            }

            switch (OverrideType)
            {
                case GetterOverrides.Child:
                    result = TargetIsAsset ? null : GetFromGameObject(FindChild(context.transform, OverrideString), findType, AddBehavior != GetButtonAttribute.AddBehavior.DontAdd);
                    break;
                case GetterOverrides.Search:
                    result = FindFirstLoaded(findType, OverrideString);
                    break;
                case GetterOverrides.Resource:
                    result = LoadResource(findType);
                    break;
#if ADDRESSABLES_INSTALLED
                case GetterOverrides.Addressable:
                    result = LoadAddressable(findType);
                    break;
#endif
                case GetterOverrides.Project:
#if UNITY_EDITOR
                    result = Application.isPlaying ? null : LoadProjectAsset(findType, OverrideString);
#else
                    result = null;
#endif
                    break;
                default:
                    result = null;
                    break;
            }
            return result != null;
        }

        public bool Get(Component context, out List<UnityEngine.Object> result)
        {
            if (IsAssetContext) throw new InvalidOperationException();
            if (context == null) throw new ArgumentNullException(nameof(context));
            Type findType = FindType;
            result = new List<UnityEngine.Object>();

            if (OverrideType == GetterOverrides.Method)
            {
                AddMethodResults(result, InvokeMethodRaw(context), findType);
                return result.Count > 0;
            }

            if (OverrideType == GetterOverrides.Default)
            {
                if (IsGlobalAsset && TryGetGlobalAsset(out UnityEngine.Object globalAsset))
                {
                    result.Add(globalAsset);
                    return true;
                }
                if (TargetIsInterface || TargetIsAsset)
                    AddLoadedObjects(result, findType, null);
                else
                    AddComponentsInChildren(result, context.gameObject, findType);
                return result.Count > 0;
            }

            switch (OverrideType)
            {
                case GetterOverrides.Child:
                    if (!TargetIsAsset)
                        AddComponentsInChildren(result, FindChild(context.transform, OverrideString), findType);
                    break;
                case GetterOverrides.Search:
                    AddLoadedObjects(result, findType, OverrideString);
                    break;
                case GetterOverrides.Resource:
                    AddResourceAssets(result, findType);
                    break;
#if ADDRESSABLES_INSTALLED
                case GetterOverrides.Addressable:
                    AddAddressableAssets(result, findType);
                    break;
#endif
                case GetterOverrides.Project:
#if UNITY_EDITOR
                    if (!Application.isPlaying) AddProjectAssets(result, findType, OverrideString);
#endif
                    break;
            }
            return result.Count > 0;
        }

        public bool Get(IObjectWrapper wrapper, Component context, out UnityEngine.Object result)
        {
            if (!Get(context, out result)) return false;
            return wrapper.TrySet(result);
        }

        public bool Get(IObjectWrapper wrapper, Component context, out List<UnityEngine.Object> result)
        {
            if (!Get(context, out result)) return false;
            result = result.FindAll(candidate => candidate != null && wrapper.TrySet(candidate));
            return result.Count > 0;
        }

        public bool Get(IObjectWrapper wrapper, ScriptableObject context, out UnityEngine.Object result)
        {
            if (!Get(context, out result)) return false;
            return wrapper.TrySet(result);
        }

        public bool Get(IObjectWrapper wrapper, ScriptableObject context, out List<UnityEngine.Object> result)
        {
            if (!Get(context, out result)) return false;
            result = result.FindAll(candidate => candidate != null && wrapper.TrySet(candidate));
            return result.Count > 0;
        }

        public bool Get(ScriptableObject context, out UnityEngine.Object result)
        {
            if (!IsAssetContext) throw new InvalidOperationException();
            if (context == null) throw new ArgumentNullException(nameof(context));
            Type findType = FindType;

            if (OverrideType == GetterOverrides.Method)
            {
                result = InvokeMethod(context, findType);
                return result != null;
            }

            if (OverrideType == GetterOverrides.Default)
            {
                if (IsGlobalAsset && TryGetGlobalAsset(out result)) return result != null;
                if (TargetIsInterface && findType.IsInstanceOfType(context))
                {
                    result = context;
                    return true;
                }
                result = FindFirstLoaded(findType, null);
                return result != null;
            }

            switch (OverrideType)
            {
                case GetterOverrides.Search:
                    result = FindFirstLoaded(findType, OverrideString);
                    break;
                case GetterOverrides.Resource:
                    result = LoadResource(findType);
                    break;
#if ADDRESSABLES_INSTALLED
                case GetterOverrides.Addressable:
                    result = LoadAddressable(findType);
                    break;
#endif
                case GetterOverrides.Project:
#if UNITY_EDITOR
                    result = Application.isPlaying ? null : LoadProjectAsset(findType, OverrideString);
#else
                    result = null;
#endif
                    break;
                default:
                    result = null;
                    break;
            }
            return result != null;
        }

        public bool Get(ScriptableObject context, out List<UnityEngine.Object> result)
        {
            if (!IsAssetContext) throw new InvalidOperationException();
            if (context == null) throw new ArgumentNullException(nameof(context));
            Type findType = FindType;
            result = new List<UnityEngine.Object>();

            if (OverrideType == GetterOverrides.Method)
            {
                AddMethodResults(result, InvokeMethodRaw(context), findType);
                return result.Count > 0;
            }

            if (OverrideType == GetterOverrides.Default)
            {
                if (IsGlobalAsset && TryGetGlobalAsset(out UnityEngine.Object globalAsset))
                    result.Add(globalAsset);
                else
                    AddLoadedObjects(result, findType, null);
                return result.Count > 0;
            }

            switch (OverrideType)
            {
                case GetterOverrides.Search:
                    AddLoadedObjects(result, findType, OverrideString);
                    break;
                case GetterOverrides.Resource:
                    AddResourceAssets(result, findType);
                    break;
#if ADDRESSABLES_INSTALLED
                case GetterOverrides.Addressable:
                    AddAddressableAssets(result, findType);
                    break;
#endif
                case GetterOverrides.Project:
#if UNITY_EDITOR
                    if (!Application.isPlaying) AddProjectAssets(result, findType, OverrideString);
#endif
                    break;
            }
            return result.Count > 0;
        }

        Type FindType
        {
            get
            {
                if (TargetType == null) throw new InvalidOperationException("TargetType must be set before using the GetterWizard.");
                return TargetIsPrefab ? typeof(GameObject) : TargetType;
            }
        }

        UnityEngine.Object GetFromGameObject(GameObject target, Type findType, bool addIfMissing = false)
        {
            if (target == null) return null;
            if (findType == typeof(GameObject)) return target;
            Component component = target.GetComponent(findType);
            if (component != null || !addIfMissing || !typeof(Component).IsAssignableFrom(findType) || findType.IsAbstract)
                return component;
#if UNITY_EDITOR
            if (Application.isPlaying || AddBehavior == GetButtonAttribute.AddBehavior.AutoAdd ||
                (AddBehavior == GetButtonAttribute.AddBehavior.AskToAdd &&
                 UnityEditor.EditorUtility.DisplayDialog("Component Not Found", $"The component of type '{findType.Name}' was not found on GameObject '{target.name}'. Would you like to add it?", "Yes", "No")))
            {
                component = target.AddComponent(findType);
                if (!Application.isPlaying) UnityEditor.Undo.RegisterCreatedObjectUndo(component, "Add Related Component");
            }
#else
            component = target.AddComponent(findType);
#endif
            return component;
        }

        GameObject FindChild(Transform root, string path)
        {
            if (root == null) return null;
            if (string.IsNullOrEmpty(path)) return root.gameObject;
            Transform child = root.Find(path);
            return child == null ? null : child.gameObject;
        }

        UnityEngine.Object FindInterfaceInChildren(Transform root, Type findType)
        {
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                UnityEngine.Object found = child.GetComponent(findType);
                if (found != null) return found;
                found = FindInterfaceInChildren(child, findType);
                if (found != null) return found;
            }
            return null;
        }

        UnityEngine.Object FindFirstLoaded(Type findType, string exactName)
        {
#if UNITY_EDITOR
            if (TargetIsPrefab) return FindFirstPrefabAsset(exactName);
#endif
            if (exactName == null && !findType.IsInterface && typeof(ScriptableObject).IsAssignableFrom(findType))
            {
                UnityEngine.Object foundAsset = ScriptableObject.FindFirstObjectByType(findType);
                if (Matches(foundAsset, findType, null)) return foundAsset;
            }

            UnityEngine.Object[] loaded = Resources.FindObjectsOfTypeAll<UnityEngine.Object>();
            foreach (UnityEngine.Object candidate in loaded)
                if (Matches(candidate, findType, exactName)) return candidate;
            return null;
        }

#if UNITY_EDITOR
        static string[] prefabAssetGuids;

        [UnityEditor.InitializeOnLoadMethod]
        static void SubscribeToProjectChanges()
        {
            UnityEditor.EditorApplication.projectChanged -= InvalidatePrefabAssetGuids;
            UnityEditor.EditorApplication.projectChanged += InvalidatePrefabAssetGuids;
        }

        static void InvalidatePrefabAssetGuids() => prefabAssetGuids = null;

        static string[] GetPrefabAssetGuids()
        {
            if (prefabAssetGuids == null)
                prefabAssetGuids = UnityEditor.AssetDatabase.FindAssets("t:Prefab");
            return prefabAssetGuids;
        }

        UnityEngine.Object FindFirstPrefabAsset(string exactName)
        {
            foreach (string guid in GetPrefabAssetGuids())
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (Matches(prefab, typeof(GameObject), exactName)) return prefab;
            }
            return null;
        }
#endif

        void AddLoadedObjects(List<UnityEngine.Object> results, Type findType, string exactName)
        {
#if UNITY_EDITOR
            if (TargetIsPrefab)
            {
                foreach (string guid in GetPrefabAssetGuids())
                {
                    string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                    GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (Matches(prefab, findType, exactName)) results.Add(prefab);
                }
                return;
            }
#endif
            UnityEngine.Object[] loaded = findType.IsInterface
                ? Resources.FindObjectsOfTypeAll<UnityEngine.Object>()
                : Resources.FindObjectsOfTypeAll(findType);
            foreach (UnityEngine.Object candidate in loaded)
                if (Matches(candidate, findType, exactName)) results.Add(candidate);
        }

        bool Matches(UnityEngine.Object candidate, Type findType, string exactName)
        {
            if (candidate == null || !findType.IsInstanceOfType(candidate)) return false;
            if (Domain != ObjectDomains.Any && !IObjectWrapper.TryGetTarget(Domain, TargetType, candidate, out _)) return false;
            if (TargetIsPrefab)
            {
                if (!(candidate is GameObject gameObject)) return false;
#if UNITY_EDITOR
                if (!UnityEditor.PrefabUtility.IsPartOfPrefabAsset(gameObject)) return false;
#else
                if (gameObject.scene.IsValid()) return false;
#endif
            }
            return exactName == null || candidate.name == exactName;
        }

        void AddComponentsInChildren(List<UnityEngine.Object> results, GameObject target, Type findType)
        {
            if (target == null) return;
            if (findType == typeof(GameObject))
            {
                foreach (Transform child in target.GetComponentsInChildren<Transform>())
                    results.Add(child.gameObject);
                return;
            }
            foreach (Component component in target.GetComponentsInChildren(findType))
                if (component != null) results.Add(component);
        }

        UnityEngine.Object LoadResource(Type findType)
        {
            if (findType.IsInterface || typeof(Component).IsAssignableFrom(findType))
                return ResolveAsset(Resources.Load(OverrideString), findType);
            return Resources.Load(OverrideString, findType);
        }

        void AddResourceAssets(List<UnityEngine.Object> results, Type findType)
        {
            foreach (UnityEngine.Object asset in Resources.LoadAll(OverrideString ?? string.Empty))
                AddAsset(results, asset, findType);
        }

        UnityEngine.Object ResolveAsset(UnityEngine.Object asset, Type findType)
        {
            if (asset is GameObject gameObject && (findType.IsInterface || typeof(Component).IsAssignableFrom(findType)))
                asset = gameObject.GetComponent(findType);
            return Matches(asset, findType, null) ? asset : null;
        }

        void AddAsset(List<UnityEngine.Object> results, UnityEngine.Object asset, Type findType)
        {
            if (asset is GameObject gameObject && (findType.IsInterface || typeof(Component).IsAssignableFrom(findType)))
            {
                foreach (Component component in gameObject.GetComponents(findType))
                    if (component != null) results.Add(component);
                return;
            }
            if (Matches(asset, findType, null)) results.Add(asset);
        }

#if UNITY_EDITOR
        UnityEngine.Object LoadProjectAsset(Type findType, string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (TargetIsPrefab)
                return ResolveAsset(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path), findType);
            if (findType.IsInterface || typeof(Component).IsAssignableFrom(findType))
                return ResolveAsset(UnityEditor.AssetDatabase.LoadMainAssetAtPath(path), findType);
            return UnityEditor.AssetDatabase.LoadAssetAtPath(path, findType);
        }

        void AddProjectAssets(List<UnityEngine.Object> results, Type findType, string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            if (UnityEditor.AssetDatabase.IsValidFolder(path))
            {
                foreach (string guid in UnityEditor.AssetDatabase.FindAssets(string.Empty, new[] { path }))
                    AddProjectAssetsAtPath(results, findType, UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
            }
            else
            {
                AddProjectAssetsAtPath(results, findType, path);
            }
        }

        void AddProjectAssetsAtPath(List<UnityEngine.Object> results, Type findType, string path)
        {
            foreach (UnityEngine.Object asset in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path))
                AddAsset(results, asset, findType);
        }
#endif

#if ADDRESSABLES_INSTALLED
        UnityEngine.Object LoadAddressable(Type findType)
        {
            object loaded = InvokeAddressables("LoadAssetAsync", new object[] { OverrideString });
            return ResolveAsset(loaded as UnityEngine.Object, findType);
        }

        void AddAddressableAssets(List<UnityEngine.Object> results, Type findType)
        {
            object loaded = InvokeAddressables("LoadAssetsAsync", new object[] { OverrideString, null });
            if (loaded is IEnumerable assets)
                foreach (object asset in assets) AddAsset(results, asset as UnityEngine.Object, findType);
        }

        object InvokeAddressables(string methodName, object[] arguments)
        {
            Type addressablesType = null;
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                addressablesType = assembly.GetType("UnityEngine.AddressableAssets.Addressables");
                if (addressablesType != null) break;
            }
            if (addressablesType == null) return null;

            foreach (MethodInfo method in addressablesType.GetMethods(BindingFlags.Public | BindingFlags.Static))
            {
                if (!method.IsGenericMethodDefinition || method.Name != methodName) continue;
                ParameterInfo[] parameters = method.GetParameters();
                if (parameters.Length != arguments.Length || parameters[0].ParameterType != typeof(object)) continue;

                object handle = method.MakeGenericMethod(typeof(UnityEngine.Object)).Invoke(null, arguments);
                if (handle == null) return null;
                handle.GetType().GetMethod("WaitForCompletion", Type.EmptyTypes)?.Invoke(handle, null);
                return handle.GetType().GetProperty("Result")?.GetValue(handle);
            }
            return null;
        }
#endif

        UnityEngine.Object InvokeMethod(UnityEngine.Object context, Type findType)
        {
            return ResolveAsset(InvokeMethodRaw(context) as UnityEngine.Object, findType);
        }

        object InvokeMethodRaw(UnityEngine.Object context)
        {
            BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.FlattenHierarchy;
            Type[] parameterTypes = MethodArguments == null
                ? Type.EmptyTypes
                : Array.ConvertAll(MethodArguments, argument => argument?.GetType() ?? typeof(object));
            MethodInfo method = context.GetType().GetMethod(OverrideString, flags, null, parameterTypes, null);
            return method?.Invoke(context, MethodArguments);
        }

        void AddMethodResults(List<UnityEngine.Object> results, object value, Type findType)
        {
            if (value is IEnumerable items && !(value is UnityEngine.Object))
            {
                foreach (object item in items) AddAsset(results, item as UnityEngine.Object, findType);
            }
            else
            {
                AddAsset(results, value as UnityEngine.Object, findType);
            }
        }

        bool TryGetGlobalAsset(out UnityEngine.Object result)
        {
            result = null;
            Type globalAssetType = TargetType;
            while (globalAssetType != null && (!globalAssetType.IsGenericType || globalAssetType.GetGenericTypeDefinition() != typeof(GlobalAsset<>)))
                globalAssetType = globalAssetType.BaseType;
            if (globalAssetType == null) return false;

            PropertyInfo property = globalAssetType.GetProperty("Get", BindingFlags.Public | BindingFlags.Static);
            result = property?.GetValue(null) as UnityEngine.Object;
            return result != null;
        }

        #endregion
    }

    public class OLDFUNCTIONMOVEELSEWHERE : PropertyAttribute
    {
        /// <summary>
        /// An optional sub-location path where the attribute should look for a component, separated by / marks. <br/>
        /// </summary>
        public string location;
        /// <summary>
        /// Optional name of an instance method (on the target MonoBehaviour) to call via reflection to obtain the component.
        /// The method must intake a bool to indicate whether to add the component if not found, and return the component if found or added. <br/>
        /// Use as a named argument: [GetButton(methodName: nameof(GetTarget))] <br/>
        /// Overrides subLocation.
        /// </summary>
        public string methodName;
        public GetterWizard Wizard { get; private set; }

        /// <summary>
        /// Places this field into a custom header on any <see cref="MonoBehaviour"/>
        /// </summary>
        /// <param name="require">Whether this parameter is considered required. Purely Editor functionality to warn of missing components</param>
        /// <param name="subLocation">The intended sub-path where the attribute should look for a component, separated by / marks.</param>
        /// <param name="methodName">Optional name of a parameterless method on the target that returns a Component/GameObject/Transform to resolve the component from.</param>
        public GetButtonAttribute(string methodName = null, string subLocation = null)
        {
            this.methodName = methodName;
            location = subLocation;
        }

        public GetButtonAttribute(GetterWizard wizard)
        {
            Wizard = wizard ?? throw new ArgumentNullException(nameof(wizard));
        }

        public GetButtonAttribute(Type targetType, ObjectDomains domain, GetterOverrides overrideType, string overrideString)
        {
            Wizard = new GetterWizard(targetType).DomainContext(domain).Override(overrideType, overrideString);
        }

        GetterWizard GetWizard(Type targetType, ObjectDomains domain, AddBehavior addBehavior)
        {
            if (Wizard == null)
                Wizard = new GetterWizard(targetType).DomainContext(domain);
            else if (Wizard.TargetType == null)
                Wizard.TargetType = targetType;

            if (!Wizard.HasOverride)
            {
                if (!string.IsNullOrEmpty(methodName))
                    Wizard.Override(GetterOverrides.Method, methodName);
                else if (!string.IsNullOrEmpty(location))
                {
                    bool componentTarget = typeof(Component).IsAssignableFrom(targetType) || targetType.IsInterface;
                    GetterOverrides locationOverride = domain == ObjectDomains.Instance ||
                        (domain == ObjectDomains.Any && componentTarget)
                        ? GetterOverrides.Child
                        : GetterOverrides.Resource;
                    Wizard.Override(locationOverride, location);
                }
            }
            Wizard.AddBehavior = addBehavior;
            if (!string.IsNullOrEmpty(methodName))
                Wizard.MethodArguments = new object[] { addBehavior != AddBehavior.DontAdd };
            return Wizard;
        }

        static ObjectDomains GetDefaultDomain(Type findType)
        {
            if (typeof(Component).IsAssignableFrom(findType) || findType == typeof(GameObject)) return ObjectDomains.Instance;
            if (typeof(ScriptableObject).IsAssignableFrom(findType)) return ObjectDomains.ScriptableObject;
            return ObjectDomains.Any;
        }

        public static bool Get(UnityEngine.Object target, IObjectWrapper wrapper, GetButtonAttribute attribute, AddBehavior addBehavior = AddBehavior.DontAdd)
        {
            if (target == null) throw new ArgumentNullException(nameof(target));
            if (wrapper == null) throw new ArgumentNullException(nameof(wrapper));

            GetterWizard wizard = attribute?.GetWizard(wrapper.TargetType, wrapper.Domain, addBehavior) ??
                new GetterWizard(wrapper) { AddBehavior = addBehavior };
            if (target is Component component)
                return wizard.Get(wrapper, component, out UnityEngine.Object _);
            if (target is ScriptableObject asset)
            {
                wizard.AssetContext();
                return wizard.Get(wrapper, asset, out UnityEngine.Object _);
            }
            return false;
        }

        public static UnityEngine.Object Get(UnityEngine.Object target, Type findType, GetButtonAttribute attribute, AddBehavior addBehavior = AddBehavior.DontAdd)
        {
            if (target == null) throw new ArgumentNullException(nameof(target));
            if (findType == null) throw new ArgumentNullException(nameof(findType));

            ObjectDomains domain = GetDefaultDomain(findType);
            GetterWizard wizard = attribute?.GetWizard(findType, domain, addBehavior) ??
                new GetterWizard(findType) { AddBehavior = addBehavior };
            if (target is Component component)
                return wizard.Get(component, out UnityEngine.Object result) ? result : null;
            if (target is ScriptableObject asset)
            {
                wizard.AssetContext();
                return wizard.Get(asset, out UnityEngine.Object result) ? result : null;
            }
            return null;
        }

        public static bool ValidContext(Type findType, Type contextType, bool getter, bool location)
        {
            if (typeof(IObjectWrapper).IsAssignableFrom(findType)) return true;
            if (!typeof(UnityEngine.Object).IsAssignableFrom(findType)) return false;

            if (getter) return true;

            if (typeof(GlobalAsset<>).IsAssignableFrom(findType)) return true;

#if UNITY_EDITOR
            if (typeof(ScriptableObject).IsAssignableFrom(findType) && !location) return true;
#endif
            if (typeof(ScriptableObject).IsAssignableFrom(findType) && location) return true;

            if (typeof(MonoBehaviour).IsAssignableFrom(contextType))
            {
                if (typeof(Component).IsAssignableFrom(findType)) return true;
                if (findType == typeof(GameObject) && location) return true;
                if (typeof(ScriptableObject).IsAssignableFrom(findType) && location) return true;
            }

            return false;
        }

        public static void Reset(UnityEngine.Object target) => target.ResetComponents();

        public enum AddBehavior
        {
            DontAdd,
            AskToAdd,
            AutoAdd
        }

#if UNITY_EDITOR
        public class ButtonElement : Button
        {
            public ButtonElement(Action clickAction) : base(clickAction) => Style();
            public ButtonElement(Action clickAction, PropertyField prop) : base(clickAction)
            {
                Style();
                prop.RegisterValueChangeCallback(ev => { this.Display(ev.changedProperty.objectReferenceValue == null); });
            }
            public ButtonElement(Action clickAction, ObjectField prop) : base(clickAction)
            {
                Style();
                prop.RegisterValueChangedCallback(ev => { this.Display(ev.newValue == null); });
            }

            void Style()
            {
                text = "G";

                style.width = 16;
                style.height = 19;
                style.marginLeft = 0;
                style.marginRight = 0;
                style.marginTop = 1;
                style.marginBottom = 0;
                style.paddingLeft = 2;
                style.paddingRight = 2;
                style.paddingTop = 0;
                style.paddingBottom = 0;
            }
        }
#endif
    }

    public enum GetterOverrides
    {
        /// <summary>
        /// Runs the default operation based on the TargetType, the context, and whether it's multiple or single.
        /// <br/> Component Context + Component Type + Single = GetComponent self.
        /// <br/> Component Context + Component Type + Multiple = GetComponentsInChildren.
        /// <br/> Component Context + Asset Type + Either = Get already loaded in memory
        /// <br/> Asset Context = Get already loaded in Memory
        /// </summary>
        Default,
        /// <summary>
        /// A custom method. Always considered valid, but makes developers responsible.
        /// </summary>
        Method,
        /// <summary>
        /// Searches a path in the Component context's GameObject's progeny. Obviously only valid in Component context.
        /// </summary>
        Child,
        /// <summary>
        /// Searches for the first applicable item in context with an exact name.
        /// </summary>
        Search,
        /// <summary>
        /// Searches a path in the Resources folder.
        /// </summary>
        Resource,
#if ADDRESSABLES_INSTALLED
            /// <summary>
            /// Searches a path using the Addressables system. May or may not be installed.
            /// </summary>
            Addressable,
#endif
        /// <summary>
        /// Searches a full project path; invalid while playing as builds do not have access.
        /// </summary>
        Project,
    }
    public enum GetterAddBehavior
    {
        DontAdd,
        AskToAdd,
        AutoAdd
    }

}
