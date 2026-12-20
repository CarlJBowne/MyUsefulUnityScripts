using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace SLS.ObjectUtilities
{
    public static class ObjectWrapping
    {
        /// <summary>
        /// Base type for Domains to allow objects from.
        /// </summary>
        public abstract class Domain
        {
            public abstract Domains DomainType { get; }
        }

        /// <summary> Allows any Unity Object. </summary>
        public class Any : Domain { public override Domains DomainType => Domains.Any; }
        /// <summary> Allows only Asset Objects. (ScriptableObject, Prefab, Scene) </summary>
        public class Asset : Domain { public override Domains DomainType => Domains.Asset; }
        /// <summary> Allows only in-scene Objects. (Component, GameObject) </summary>
        public class Instance : Domain { public override Domains DomainType => Domains.Instance; }
        /// <summary> Allows only Prefab Asset Objects. </summary>
        public class Prefab : Domain { public override Domains DomainType => Domains.Prefab; }
        /// <summary> Allows only Scriptable Object Assets. </summary>
        public class ScriptableObject : Domain { public override Domains DomainType => Domains.ScriptableObject; }

        public enum Domains
        {
            /// <summary> Allows any Unity Object. </summary>
            Any,
            /// <summary> Allows only Asset Objects. (ScriptableObject, Prefab, Scene) </summary>
            Asset,
            /// <summary> Allows only in-scene Instance Objects. Component/GameObject </summary>
            Instance,
            /// <summary> Allows only Prefab Asset Objects. </summary>
            Prefab,
            /// <summary> Allows only Scriptable Object Assets. </summary>
            ScriptableObject,
        }

        public static Domains GetDomain(Type domainType)
        {
            if (domainType == null) throw new ArgumentNullException(nameof(domainType));
            if (!typeof(Domain).IsAssignableFrom(domainType) || domainType.IsAbstract)
                throw new ArgumentException("Domain type must be a concrete ObjectWrapping.Domain type.", nameof(domainType));
            if (!(Activator.CreateInstance(domainType) is Domain domain))
                throw new ArgumentException($"Unable to create domain type '{domainType}'.", nameof(domainType));
            return ValidateDomain(domain.DomainType);
        }

        public static Domains ValidateDomain(Domains domain)
        {
            if (!Enum.IsDefined(typeof(Domains), domain))
                throw new ArgumentOutOfRangeException(nameof(domain), domain, "Unknown object wrapper domain.");
            return domain;
        }
    }

    public interface IObjectWrapper
    {
        UnityEngine.Object OBJ { get; }
        UnityEngine.Object Target { get; }
        ObjectWrapping.Domains Domain { get; }
        Type TargetType { get; }
        Type UnityType { get; }
        Type OtherType { get; }
        bool CanAccess(UnityEngine.Object value);
        bool TrySet(UnityEngine.Object value);
    }

    public interface IObjectWrapper<TTarget> : IObjectWrapper where TTarget : class
    {
        TTarget Value { get; }
    }

    [Serializable]
    public abstract class ObjectWrapperBase : IObjectWrapper
    {
        [SerializeField] UnityEngine.Object serializedObject;

        protected ObjectWrapperBase(ObjectWrapping.Domains domain, Type targetType)
        {
            Domain = ObjectWrapping.ValidateDomain(domain);
            TargetType = ObjectWrapperValidation.ValidateTargetType(targetType);
        }

        protected ObjectWrapperBase(Type domainType, Type targetType)
            : this(ObjectWrapping.GetDomain(domainType), targetType) { }

        public ObjectWrapping.Domains Domain { get; }
        public Type TargetType { get; }
        public Type UnityType => typeof(UnityEngine.Object);
        public Type OtherType => TargetType;
        public UnityEngine.Object OBJ => CanAccess(serializedObject) ? serializedObject : null;
        public UnityEngine.Object Target => WrapperAccess.ResolveTarget(TargetType, OBJ);

        public virtual bool CanAccess(UnityEngine.Object value) => WrapperAccess.CanAccess(Domain, TargetType, value);

        public virtual bool TrySet(UnityEngine.Object value)
        {
            if (value == null)
            {
                serializedObject = null;
                return true;
            }
            if (!CanAccess(value)) return false;
            serializedObject = WrapperAccess.Normalize(Domain, value);
            return true;
        }
    }

    [Serializable]
    public class ObjectWrapper : ObjectWrapperBase
    {
        public ObjectWrapper(Type targetType) : this(ObjectWrapping.Domains.Any, targetType) { }
        public ObjectWrapper(ObjectWrapping.Domains domain, Type targetType) : base(domain, targetType) { }
        public ObjectWrapper(Type domainType, Type targetType) : base(domainType, targetType) { }
    }

    [Serializable]
    public class ObjectWrapper<TTarget, TDomain> : ObjectWrapperBase, IObjectWrapper<TTarget>
        where TDomain : ObjectWrapping.Domain
        where TTarget : class
    {
        public ObjectWrapper() : base(typeof(TDomain), typeof(TTarget)) { }
        public ObjectWrapper(Type targetType) : base(typeof(TDomain), targetType ?? typeof(TTarget)) { }

        public TTarget Value => Target as TTarget;
    }

    static class ObjectWrapperValidation
    {
        public static Type ValidateTargetType(Type targetType)
        {
            if (targetType == null) throw new ArgumentNullException(nameof(targetType));
            if (targetType.ContainsGenericParameters || (!typeof(UnityEngine.Object).IsAssignableFrom(targetType) && !targetType.IsInterface))
                throw new ArgumentException("Target type must be a closed UnityEngine.Object type or interface.", nameof(targetType));
            return targetType;
        }
    }

    static class WrapperAccess
    {
        public static bool CanAccess(ObjectWrapping.Domains domain, Type targetType, UnityEngine.Object value)
        {
            if (value == null) return false;
            UnityEngine.Object normalized = Normalize(domain, value);
            return normalized != null && IsInDomain(domain, normalized) && ResolveTarget(targetType, normalized) != null;
        }

        public static UnityEngine.Object Normalize(ObjectWrapping.Domains domain, UnityEngine.Object value)
        {
            if (value == null) return null;
            if (domain != ObjectWrapping.Domains.Prefab &&
                !(domain == ObjectWrapping.Domains.Asset && value is Component)) return value;

            GameObject gameObject = GetGameObject(value);
            return gameObject != null && IsPrefabAsset(gameObject) ? gameObject.transform.root.gameObject :
                domain == ObjectWrapping.Domains.Prefab ? null : value;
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

        static bool IsInDomain(ObjectWrapping.Domains domain, UnityEngine.Object value)
        {
            switch (domain)
            {
                case ObjectWrapping.Domains.Any: return true;
                case ObjectWrapping.Domains.Asset: return IsAsset(value);
                case ObjectWrapping.Domains.Instance: return IsSceneObject(value);
                case ObjectWrapping.Domains.Prefab: return value is GameObject prefab && IsPrefabAsset(prefab);
                case ObjectWrapping.Domains.ScriptableObject: return value is UnityEngine.ScriptableObject && IsAsset(value);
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

#if UNITY_EDITOR
    public static class ObjectWrapperEditorUtilities
    {
        public static SerializedProperty FindObjectProperty(SerializedProperty wrapperProperty)
        {
            return FindRelativeProperty(wrapperProperty, "serializedObject");
        }

        public static SerializedProperty FindObjectsProperty(SerializedProperty wrapperProperty)
        {
            return FindRelativeProperty(wrapperProperty, "serializedObjects");
        }

        public static void DrawObjectField(Rect position, SerializedProperty wrapperProperty, GUIContent label, IObjectWrapper wrapper, bool allowSceneObjects)
        {
            if (wrapper == null) throw new ArgumentNullException(nameof(wrapper));
            if (wrapper.UnityType == null || !typeof(UnityEngine.Object).IsAssignableFrom(wrapper.UnityType))
                throw new InvalidOperationException("The wrapper's Unity type must derive from UnityEngine.Object.");

            SerializedProperty objectProperty = FindObjectProperty(wrapperProperty);
            UnityEngine.Object selected = EditorGUI.ObjectField(
                position, label, objectProperty.objectReferenceValue, wrapper.UnityType, allowSceneObjects);
            if (selected != objectProperty.objectReferenceValue)
                TrySetObjectReference(wrapperProperty, wrapper, selected);
        }

        public static bool TrySetObjectReference(SerializedProperty wrapperProperty, IObjectWrapper wrapper, UnityEngine.Object value)
        {
            if (wrapper == null) throw new ArgumentNullException(nameof(wrapper));
            if (value != null && !wrapper.CanAccess(value)) return false;
            FindObjectProperty(wrapperProperty).objectReferenceValue = NormalizeForSerialization(wrapper.Domain, value);
            return true;
        }

        //public static bool TrySetListObjectReference(SerializedProperty wrapperProperty, IWrappedList wrapper, int index, UnityEngine.Object value)
        //{
        //    if (wrapper == null) throw new ArgumentNullException(nameof(wrapper));
        //    if (index < 0 || index >= wrapperProperty.arraySize) throw new ArgumentOutOfRangeException(nameof(index));
        //    if (value != null && !wrapper.CanAccess(value)) return false;
        //    wrapperProperty.GetArrayElementAtIndex(index).objectReferenceValue = NormalizeForSerialization(wrapper.Domain, value);
        //    return true;
        //}

        static UnityEngine.Object NormalizeForSerialization(ObjectWrapping.Domains domain, UnityEngine.Object value)
        {
            if ((domain == ObjectWrapping.Domains.Prefab || domain == ObjectWrapping.Domains.Asset) && value is Component component)
                return component.transform.root.gameObject;
            return value;
        }

        public static void DrawList(Rect position, SerializedProperty wrapperProperty, GUIContent label)
        {
            EditorGUI.PropertyField(position, FindObjectsProperty(wrapperProperty), label, true);
        }

        //public static void DrawListElement(Rect position, SerializedProperty wrapperProperty, IWrappedList wrapper, int index, GUIContent label, bool allowSceneObjects)
        //{
        //    if (wrapper == null) throw new ArgumentNullException(nameof(wrapper));
        //    SerializedProperty listProperty = FindObjectsProperty(wrapperProperty);
        //    if (index < 0 || index >= listProperty.arraySize) throw new ArgumentOutOfRangeException(nameof(index));
        //
        //    SerializedProperty element = listProperty.GetArrayElementAtIndex(index);
        //    UnityEngine.Object selected = EditorGUI.ObjectField(
        //        position, label, element.objectReferenceValue, wrapper.UnityType, allowSceneObjects);
        //    if (selected != element.objectReferenceValue)
        //        TrySetListObjectReference(listProperty, wrapper, index, selected);
        //}

        public static float GetListHeight(SerializedProperty wrapperProperty, GUIContent label)
        {
            return EditorGUI.GetPropertyHeight(FindObjectsProperty(wrapperProperty), label, true);
        }

        static SerializedProperty FindRelativeProperty(SerializedProperty wrapperProperty, string name)
        {
            if (wrapperProperty == null) throw new ArgumentNullException(nameof(wrapperProperty));
            SerializedProperty property = wrapperProperty.FindPropertyRelative(name);
            if (property == null)
                throw new InvalidOperationException($"The serialized wrapper does not contain a '{name}' property.");
            return property;
        }
    }
#endif
}
