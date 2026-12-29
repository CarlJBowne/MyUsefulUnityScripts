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
        #region Config
        /// <summary>
        /// The target type trying to be acquired.
        /// </summary>
        public Type TargetType;

        public ObjectDomain TargetDomain = ObjectDomain.Any;
        public ObjectDomain ContextDomain = ObjectDomain.Instance;

        public GetterOverrides OverrideType;
        public string OverrideString;
        public GetterAddBehavior AddBehavior;

        public GetButtonAttribute OverrideAttribute
        {
            set
            {
                if (value is null) return;
                OverrideType = value.Type;
                OverrideString = value.Data;
            }
        }
        #endregion

        #region Data
        public bool TargetIsAsset => TargetType != null && (TargetDomain is ObjectDomain.Asset or ObjectDomain.ScriptableObject or ObjectDomain.Prefab ||
            TargetType.IsAssignableTo<ScriptableObject>() || TargetType.IsAssignableTo<Prefab>());
        public bool TargetIsInterface => TargetType != null && (TargetType.IsInterface ||
            (TargetType.IsAssignableTo(typeof(Prefab<>)) && TargetType.GetGenericArguments(typeof(Prefab<>))[0].IsInterface));
        public bool TargetIsPrefab => TargetDomain == ObjectDomain.Prefab ||
            (TargetType != null && TargetType.IsAssignableTo<Prefab>());
        public bool HasOverride => OverrideType != GetterOverrides.Default;
        public bool IsGlobalAsset => TargetType != null && TargetType.IsAssignableTo(typeof(GlobalAsset<>));
        public bool IsAssetContext => ContextDomain is ObjectDomain.Asset or ObjectDomain.Prefab or ObjectDomain.ScriptableObject;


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
            TargetDomain = wrapper.Domain;
            TargetType = IObjectWrapper.ValidateTargetType(wrapper.TargetType);
        }
        public static GetterWizard New<T>() => new(typeof(T));
        public static GetterWizard New(IObjectWrapper wrapper) => new(wrapper);
        public static GetterWizard NewSceneObject<T>() where T : UnityEngine.Object => new(typeof(T));
        public static GetterWizard NewAsset<T>() => new(typeof(T));
        public static GetterWizard NewInterface<T>() => new(typeof(T));
        public static GetterWizard NewPrefab<T>() where T : Prefab => new(typeof(T));
        public GetterWizard Override(GetterOverrides type, string value)
        {
            OverrideType = type;
            OverrideString = value;
            return this;
        }
        public GetterWizard AssetContext(bool value = true)
        {
            ContextDomain = value ? ObjectDomain.Asset : ObjectDomain.Instance;
            return this;
        }
        public GetterWizard DomainContext(ObjectDomain domain)
        {
            TargetDomain = domain;
            return this;
        }
        #endregion

        #region Usage

        public bool Get(Component context, out UnityEngine.Object result)
        {
            if (IsAssetContext) throw new InvalidOperationException();
            if (context == null) throw new ArgumentNullException(nameof(context));
            Type TargetType = FindType;

            if (OverrideType == GetterOverrides.Method)
            {
                result = InvokeMethod(context);
                return result != null;
            }

            if (OverrideType == GetterOverrides.Default)
            {
                if (IsGlobalAsset && TryGetGlobalAsset(out result)) return result != null;

                if (TargetIsInterface)
                {
                    result = context.GetComponent(TargetType);
                    if (result != null) return true;
                    result = FindInterfaceInChildren(context.transform);
                    if (result != null) return true;
                    result = FindFirstLoaded(null);
                    return result != null;
                }
                if (TargetIsAsset)
                {
                    result = FindFirstLoaded(null);
                    return result != null;
                }
                result = GetFromGameObject(context.gameObject, AddBehavior != GetterAddBehavior.DontAdd);
                return result != null;
            }

            switch (OverrideType)
            {
                case GetterOverrides.Child:
                    result = TargetIsAsset ? null : GetFromGameObject(FindChild(context.transform, OverrideString), AddBehavior != GetterAddBehavior.DontAdd);
                    break;
                case GetterOverrides.Search:
                    result = FindFirstLoaded(OverrideString);
                    break;
                case GetterOverrides.Resource:
                    result = LoadResource();
                    break;
#if ADDRESSABLES_INSTALLED
                case GetterOverrides.Addressable:
                    result = LoadAddressable();
                    break;
#endif
                case GetterOverrides.Project:
#if UNITY_EDITOR
                    result = Application.isPlaying ? null : LoadProjectAsset(OverrideString);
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
            Type TargetType = FindType;
            result = new List<UnityEngine.Object>();

            if (OverrideType == GetterOverrides.Method)
            {
                AddMethodResults(result, InvokeMethodRaw(context));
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
                    AddLoadedObjects(result, null);
                else
                    AddComponentsInChildren(result, context.gameObject);
                return result.Count > 0;
            }

            switch (OverrideType)
            {
                case GetterOverrides.Child:
                    if (!TargetIsAsset)
                        AddComponentsInChildren(result, FindChild(context.transform, OverrideString));
                    break;
                case GetterOverrides.Search:
                    AddLoadedObjects(result, OverrideString);
                    break;
                case GetterOverrides.Resource:
                    AddResourceAssets(result);
                    break;
#if ADDRESSABLES_INSTALLED
                case GetterOverrides.Addressable:
                    AddAddressableAssets(result, TargetType);
                    break;
#endif
                case GetterOverrides.Project:
#if UNITY_EDITOR
                    if (!Application.isPlaying) AddProjectAssets(result, OverrideString);
#endif
                    break;
            }
            return result.Count > 0;
        }

        public bool Get(ScriptableObject context, out UnityEngine.Object result)
        {
            if (!IsAssetContext) throw new InvalidOperationException();
            if (context == null) throw new ArgumentNullException(nameof(context));
            Type TargetType = FindType;

            if (OverrideType == GetterOverrides.Method)
            {
                result = InvokeMethod(context);
                return result != null;
            }

            if (OverrideType == GetterOverrides.Default)
            {
                if (IsGlobalAsset && TryGetGlobalAsset(out result)) return result != null;
                if (TargetIsInterface && TargetType.IsInstanceOfType(context))
                {
                    result = context;
                    return true;
                }
                result = FindFirstLoaded(null);
                return result != null;
            }

            switch (OverrideType)
            {
                case GetterOverrides.Search:
                    result = FindFirstLoaded(OverrideString);
                    break;
                case GetterOverrides.Resource:
                    result = LoadResource();
                    break;
#if ADDRESSABLES_INSTALLED
                case GetterOverrides.Addressable:
                    result = LoadAddressable();
                    break;
#endif
                case GetterOverrides.Project:
#if UNITY_EDITOR
                    result = Application.isPlaying ? null : LoadProjectAsset(OverrideString);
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
            Type TargetType = FindType;
            result = new List<UnityEngine.Object>();

            if (OverrideType == GetterOverrides.Method)
            {
                AddMethodResults(result, InvokeMethodRaw(context));
                return result.Count > 0;
            }

            if (OverrideType == GetterOverrides.Default)
            {
                if (IsGlobalAsset && TryGetGlobalAsset(out UnityEngine.Object globalAsset))
                    result.Add(globalAsset);
                else
                    AddLoadedObjects(result, null);
                return result.Count > 0;
            }

            switch (OverrideType)
            {
                case GetterOverrides.Search:
                    AddLoadedObjects(result, OverrideString);
                    break;
                case GetterOverrides.Resource:
                    AddResourceAssets(result);
                    break;
#if ADDRESSABLES_INSTALLED
                case GetterOverrides.Addressable:
                    AddAddressableAssets(result, TargetType);
                    break;
#endif
                case GetterOverrides.Project:
#if UNITY_EDITOR
                    if (!Application.isPlaying) AddProjectAssets(result, OverrideString);
#endif
                    break;
            }
            return result.Count > 0;
        }

        public bool Get(UnityEngine.Object context, out UnityEngine.Object result) =>
            context is Component C ? Get(C, out result) : Get(context as ScriptableObject, out result);
        public bool Get(UnityEngine.Object context, out List<UnityEngine.Object> result) =>
            context is Component C ? Get(C, out result) : Get(context as ScriptableObject, out result);

        Type FindType
        {
            get
            {
                if (TargetType == null) throw new InvalidOperationException("TargetType must be set before using the GetterWizard.");
                return TargetIsPrefab ? typeof(GameObject) : TargetType;
            }
        }

        UnityEngine.Object GetFromGameObject(GameObject target, bool addIfMissing = false)
        {
            if (target == null) return null;
            if (TargetType == typeof(GameObject)) return target;
            Component component = target.GetComponent(TargetType);
            if (component != null || !addIfMissing || !typeof(Component).IsAssignableFrom(TargetType) || TargetType.IsAbstract)
                return component;
#if UNITY_EDITOR
            if (Application.isPlaying || AddBehavior == GetterAddBehavior.AutoAdd ||
                (AddBehavior == GetterAddBehavior.AskToAdd &&
                 UnityEditor.EditorUtility.DisplayDialog("Component Not Found", $"The component of type '{TargetType.Name}' was not found on GameObject '{target.name}'. Would you like to add it?", "Yes", "No")))
            {
                component = target.AddComponent(TargetType);
                if (!Application.isPlaying) UnityEditor.Undo.RegisterCreatedObjectUndo(component, "Add Related Component");
            }
#else
            component = target.AddComponent(TargetType);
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

        UnityEngine.Object FindInterfaceInChildren(Transform root)
        {
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                UnityEngine.Object found = child.GetComponent(TargetType);
                if (found != null) return found;
                found = FindInterfaceInChildren(child);
                if (found != null) return found;
            }
            return null;
        }

        UnityEngine.Object FindFirstLoaded(string exactName)
        {
#if UNITY_EDITOR
            if (TargetIsPrefab) return FindFirstPrefabAsset(exactName);
#endif
            if (exactName == null && !TargetType.IsInterface && typeof(ScriptableObject).IsAssignableFrom(TargetType))
            {
                UnityEngine.Object foundAsset = ScriptableObject.FindFirstObjectByType(TargetType);
                if (Matches(foundAsset, null)) return foundAsset;
            }

            UnityEngine.Object[] loaded = Resources.FindObjectsOfTypeAll<UnityEngine.Object>();
            foreach (UnityEngine.Object candidate in loaded)
                if (Matches(candidate, exactName)) return candidate;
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
                if (Matches(prefab, exactName)) return prefab;
            }
            return null;
        }
#endif

        void AddLoadedObjects(List<UnityEngine.Object> results, string exactName)
        {
#if UNITY_EDITOR
            if (TargetIsPrefab)
            {
                foreach (string guid in GetPrefabAssetGuids())
                {
                    string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                    GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (Matches(prefab, exactName)) results.Add(prefab);
                }
                return;
            }
#endif
            UnityEngine.Object[] loaded = TargetType.IsInterface
                ? Resources.FindObjectsOfTypeAll<UnityEngine.Object>()
                : Resources.FindObjectsOfTypeAll(TargetType);
            foreach (UnityEngine.Object candidate in loaded)
                if (Matches(candidate, exactName)) results.Add(candidate);
        }

        bool Matches(UnityEngine.Object candidate, string exactName)
        {
            if (candidate == null || !TargetType.IsInstanceOfType(candidate)) return false;
            if (TargetDomain != ObjectDomain.Any && !IObjectWrapper.TryGetTarget(TargetDomain, this.TargetType, candidate, out _)) return false;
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

        void AddComponentsInChildren(List<UnityEngine.Object> results, GameObject target)
        {
            if (target == null) return;
            if (TargetType == typeof(GameObject))
            {
                foreach (Transform child in target.GetComponentsInChildren<Transform>())
                    results.Add(child.gameObject);
                return;
            }
            foreach (Component component in target.GetComponentsInChildren(TargetType))
                if (component != null) results.Add(component);
        }

        UnityEngine.Object LoadResource()
        {
            if (TargetType.IsInterface || typeof(Component).IsAssignableFrom(TargetType))
                return ResolveAsset(Resources.Load(OverrideString));
            return Resources.Load(OverrideString, TargetType);
        }

        void AddResourceAssets(List<UnityEngine.Object> results)
        {
            foreach (UnityEngine.Object asset in Resources.LoadAll(OverrideString ?? string.Empty))
                AddAsset(results, asset);
        }

        UnityEngine.Object ResolveAsset(UnityEngine.Object asset)
        {
            if (asset is GameObject gameObject && (TargetType.IsInterface || typeof(Component).IsAssignableFrom(TargetType)))
                asset = gameObject.GetComponent(TargetType);
            return Matches(asset, null) ? asset : null;
        }

        void AddAsset(List<UnityEngine.Object> results, UnityEngine.Object asset)
        {
            if (asset is GameObject gameObject && (TargetType.IsInterface || typeof(Component).IsAssignableFrom(TargetType)))
            {
                foreach (Component component in gameObject.GetComponents(TargetType))
                    if (component != null) results.Add(component);
                return;
            }
            if (Matches(asset, null)) results.Add(asset);
        }

#if UNITY_EDITOR
        UnityEngine.Object LoadProjectAsset(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (TargetIsPrefab)
                return ResolveAsset(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path));
            if (TargetType.IsInterface || typeof(Component).IsAssignableFrom(TargetType))
                return ResolveAsset(UnityEditor.AssetDatabase.LoadMainAssetAtPath(path));
            return UnityEditor.AssetDatabase.LoadAssetAtPath(path, TargetType);
        }

        void AddProjectAssets(List<UnityEngine.Object> results, string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            if (UnityEditor.AssetDatabase.IsValidFolder(path))
            {
                foreach (string guid in UnityEditor.AssetDatabase.FindAssets(string.Empty, new[] { path }))
                    AddProjectAssetsAtPath(results, UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
            }
            else
            {
                AddProjectAssetsAtPath(results, path);
            }
        }

        void AddProjectAssetsAtPath(List<UnityEngine.Object> results, string path)
        {
            foreach (UnityEngine.Object asset in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path))
                AddAsset(results, asset);
        }
#endif

#if ADDRESSABLES_INSTALLED
        UnityEngine.Object LoadAddressable()
        {
            object loaded = InvokeAddressables("LoadAssetAsync", new object[] { OverrideString });
            return ResolveAsset(loaded as UnityEngine.Object, TargetType);
        }

        void AddAddressableAssets(List<UnityEngine.Object> results, Type TargetType)
        {
            object loaded = InvokeAddressables("LoadAssetsAsync", new object[] { OverrideString, null });
            if (loaded is IEnumerable assets)
                foreach (object asset in assets) AddAsset(results, asset as UnityEngine.Object, TargetType);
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

        UnityEngine.Object InvokeMethod(UnityEngine.Object context)
        {
            return ResolveAsset(InvokeMethodRaw(context) as UnityEngine.Object);
        }

        object InvokeMethodRaw(UnityEngine.Object context)
        {
            BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.FlattenHierarchy;
            MethodInfo method = context.GetType().GetMethod(OverrideString, flags);
            return method?.Invoke(context, null);
        }

        void AddMethodResults(List<UnityEngine.Object> results, object value)
        {
            if (value is IEnumerable items && !(value is UnityEngine.Object))
            {
                foreach (object item in items) AddAsset(results, item as UnityEngine.Object);
            }
            else
            {
                AddAsset(results, value as UnityEngine.Object);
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

    public static class Xtensions_List_Populators
    {
        public static void Populate(this IList target, IList values)
        {
            if(target is IDictionary d)
            {
                d.Populate(values);
                return;
            }

            Type targetType = target.GetType().GetGenericArgument(typeof(IList<>));
            if (!targetType.Is<IObjectWrapper>()) foreach (var item in values) target.Add(item);
            else foreach (var item in values)
            {
                IObjectWrapper newWrapper = Activator.CreateInstance(targetType) as IObjectWrapper;
                if (newWrapper == null) continue;
                if (!newWrapper.TrySet(item as UnityEngine.Object)) continue;
                target.Add(newWrapper);
            }
        }
        public static void Populate(this IDictionary target, IList values)
        {
            Type targetType = target.GetType().GetGenericArgument(typeof(IDictionary<,>), 1);
            Type keyType = target.GetType().GetGenericArgument(typeof(IDictionary<,>));

            foreach (var item in values)
            {
                if (keyType == typeof(GameObject))
                {
                    object input = Value(item);
                    if (input == null || item is not Component C) continue;
                    target.Add(C.gameObject, input);
                }
                else if (keyType == typeof(UnityEngine.Object))
                {
                    object input = Value(item);
                    if (input == null) continue;
                    if (item is Component C) target.Add(C.gameObject, input);
                    else if (item is ScriptableObject S) target.Add(S, input);
                    else continue;
                }
                else if (keyType == typeof(ScriptableObject))
                {
                    object input = Value(item);
                    if (input == null || item is not ScriptableObject S) continue;
                    target.Add(S, input);
                }
                else if (keyType == typeof(string))
                {
                    object input = Value(item);
                    if (input == null) continue;
                    if (item is Component C) target.Add(C.gameObject.name, input);
                    else if (item is ScriptableObject S) target.Add(S.name, input);
                    else continue;
                }

                object Value(object input)
                {
                    if (targetType.Is<IObjectWrapper>())
                    {
                        IObjectWrapper wrapper = Activator.CreateInstance(targetType) as IObjectWrapper;
                        if (!wrapper.TrySet(input as UnityEngine.Object)) return null;
                        return wrapper;
                    }
                    else return input;
                }
            }
        }
    }
}
