using System;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace SLS.ObjectUtilities
{
    public interface IObjectWrapper
    {
        UnityEngine.Object serializedObject { get; set; }
        UnityEngine.Object Target { get; }
        ObjectDomains Domain { get; }
        Type TargetType { get; }
        bool CanAccess(UnityEngine.Object value);
        bool TryGetTarget(UnityEngine.Object value, out UnityEngine.Object target);
        bool TrySet(UnityEngine.Object value);

        public static Type ValidateTargetType(Type targetType)
        {
            if (targetType == null) throw new ArgumentNullException(nameof(targetType));
            if (targetType.ContainsGenericParameters || (!typeof(UnityEngine.Object).IsAssignableFrom(targetType) && !targetType.IsInterface))
                throw new ArgumentException("Target type must be a closed UnityEngine.Object type or interface.", nameof(targetType));
            return targetType;
        }

        public static bool TryGetTarget(ObjectDomains domain, Type targetType, UnityEngine.Object value, out UnityEngine.Object target)
        {
            target = null;
            if (value == null) return false;

            UnityEngine.Object domainObject = GetDomainObject(domain, value);
            if (domainObject == null || !IsInDomain(domain, domainObject)) return false;
            target = ResolveTarget(targetType, value);
            return target != null;
        }

        public static UnityEngine.Object ResolveTarget(Type targetType, UnityEngine.Object value)
        {
            if (value == null) return null;
            if (targetType.IsInstanceOfType(value)) return value;
            GameObject gameObject = GetGameObject(value);
            if (gameObject == null) return null;
            if (targetType == typeof(GameObject)) return gameObject;
            return gameObject.GetComponent(targetType);
        }

        static UnityEngine.Object GetDomainObject(ObjectDomains domain, UnityEngine.Object value)
        {
            GameObject gameObject = GetGameObject(value);
            if (gameObject == null) return value;
            if (domain == ObjectDomains.Prefab ||
                (domain == ObjectDomains.Asset && IsPrefabAsset(gameObject)))
                return gameObject.transform.root.gameObject;
            if (domain == ObjectDomains.Instance) return gameObject;
            return value;
        }

        static bool IsInDomain(ObjectDomains domain, UnityEngine.Object value)
        {
            switch (domain)
            {
                case ObjectDomains.Any: return true;
                case ObjectDomains.Asset: return IsAsset(value);
                case ObjectDomains.Instance: return IsSceneObject(value);
                case ObjectDomains.Prefab: return value is GameObject prefab && IsPrefabAsset(prefab);
                case ObjectDomains.ScriptableObject: return value is UnityEngine.ScriptableObject && IsAsset(value);
                default: return false;
            }
        }

        static bool IsAsset(UnityEngine.Object value)
        {
            if (value is UnityEngine.ScriptableObject)
            {
#if UNITY_EDITOR
                return UnityEditor.EditorUtility.IsPersistent(value);
#else
                return true;
#endif
            }
            if (value is GameObject gameObject) return IsPrefabAsset(gameObject);
#if UNITY_EDITOR
            return value is UnityEditor.SceneAsset;
#else
            return false;
#endif
        }

        static bool IsSceneObject(UnityEngine.Object value)
        {
            GameObject gameObject = GetGameObject(value);
            return gameObject != null && gameObject.scene.IsValid();
        }

        static bool IsPrefabAsset(GameObject gameObject)
        {
#if UNITY_EDITOR
            return UnityEditor.PrefabUtility.IsPartOfPrefabAsset(gameObject);
#else
            return !gameObject.scene.IsValid();
#endif
        }

        static GameObject GetGameObject(UnityEngine.Object value)
        {
            if (value is GameObject gameObject) return gameObject;
            return value is Component component ? component.gameObject : null;
        }
    }

    public interface IObjectWrapper<TTarget> : IObjectWrapper where TTarget : class
    {
        TTarget Value { get; }
    }

    [Serializable]
    public class ObjectWrapper : IObjectWrapper
    {
        [SerializeField] UnityEngine.Object serializedObject;

        public ObjectWrapper(Type targetType) : this(ObjectDomains.Any, targetType) { }

        public ObjectWrapper(ObjectDomains domain, Type targetType)
        {
            Domain = ObjectDomain.ValidateDomain(domain);
            TargetType = IObjectWrapper.ValidateTargetType(targetType);
        }

        public ObjectWrapper(Type domainType, Type targetType)
            : this(ObjectDomain.GetDomain(domainType), targetType) { }

        public ObjectDomains Domain { get; }
        public Type TargetType { get; }
        UnityEngine.Object IObjectWrapper.serializedObject
        {
            get => serializedObject;
            set => TrySet(value);
        }
        public UnityEngine.Object Target
        {
            get
            {
                TryGetTarget(serializedObject, out UnityEngine.Object target);
                return target;
            }
        }

        public virtual bool CanAccess(UnityEngine.Object value) => TryGetTarget(value, out _);

        public virtual bool TryGetTarget(UnityEngine.Object value, out UnityEngine.Object target) =>
            IObjectWrapper.TryGetTarget(Domain, TargetType, value, out target);

        public virtual bool TrySet(UnityEngine.Object value)
        {
            if (value == null)
            {
                serializedObject = null;
                return true;
            }
            if (!TryGetTarget(value, out UnityEngine.Object target)) return false;
            serializedObject = target;
            return true;
        }
    }

    [Serializable]
    public class ObjectWrapper<TTarget, TDomain> : ObjectWrapper, IObjectWrapper<TTarget>
        where TDomain : ObjectDomain
        where TTarget : class
    {
        public ObjectWrapper() : base(typeof(TDomain), typeof(TTarget)) { }
        public ObjectWrapper(Type targetType) : base(typeof(TDomain), targetType ?? typeof(TTarget)) { }

        public TTarget Value => Target as TTarget;
    }

#if UNITY_EDITOR
    public static class ObjectWrapperEditorUtilities
    {
        public static SerializedProperty FindObjectProperty(SerializedProperty wrapperProperty)
        {
            if (wrapperProperty == null) throw new ArgumentNullException(nameof(wrapperProperty));
            SerializedProperty property = wrapperProperty.FindPropertyRelative("serializedObject");
            if (property == null)
                throw new InvalidOperationException("The serialized wrapper does not contain a 'serializedObject' field.");
            return property;
        }
    }
#endif
}
