using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SLS.ObjectUtilities
{
    /// <summary>
    /// Base type for Domains to allow objects from.
    /// </summary>
    public abstract class ObjectDomains
    {

        /// <summary> Allows any Unity Object. </summary>
        public class Any : ObjectDomains { }
        /// <summary> Allows only Asset Objects. (ScriptableObject, Prefab, Scene) </summary>
        public class Asset : ObjectDomains { }
        /// <summary> Allows only in-scene Objects. (Component, GameObject) </summary>
        public class Instance : ObjectDomains { }
        /// <summary> Allows only Prefab Asset Objects. </summary>
        public class Prefab : Asset { }
        /// <summary> Allows only Scriptable Object Assets. </summary>
        public class ScriptableObject : Asset { }


        public static ObjectDomain EnumFromType(Type T) =>
            T == typeof(Any) ? ObjectDomain.Any
            : T == typeof(Asset) ? ObjectDomain.Asset
            : T == typeof(Instance) ? ObjectDomain.Instance
            : T == typeof(Prefab) ? ObjectDomain.Prefab
            : T == typeof(ScriptableObject) ? ObjectDomain.ScriptableObject
            : default;

        public static Type TypeFromEnum(ObjectDomain D) =>
            D == ObjectDomain.Any ? typeof(Any)
            : D == ObjectDomain.Asset ? typeof(Asset)
            : D == ObjectDomain.Instance ? typeof(Instance)
            : D == ObjectDomain.Prefab ? typeof(Prefab)
            : D == ObjectDomain.ScriptableObject ? typeof(ScriptableObject)
            : default;
        
        public static ObjectDomain GetContextDomain(UnityEngine.Object context)
        {
            if (context.GetType().IsAssignableTo<ScriptableObject>()) return ObjectDomain.Asset;
            else

#if UNITY_EDITOR
                return (UnityEditor.PrefabUtility.IsPartOfPrefabAsset(context) && !PrefabStageUtility.GetPrefabStage((context as Component).gameObject)) ? ObjectDomain.Asset : ObjectDomain.Instance;
#else
                return (context as Component).gameObject.scene.IsValid() ? ObjectDomains.Instance : ObjectDomains.Asset;
#endif

        }
    }

    public class ObjectDomainAttribute : ComponentDecoratorBase
    {
        public ObjectDomain domain;
        public ObjectDomainAttribute(ObjectDomain domain) => this.domain = domain;
        public ObjectDomainAttribute(Type type) => this.domain = ObjectDomains.EnumFromType(type);
    }

    public enum ObjectDomain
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
}
