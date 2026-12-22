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
    public abstract class ObjectDomain
    {
        public abstract ObjectDomains DomainType { get; }
        public abstract bool ValidInAssetContext { get; }

        /// <summary> Allows any Unity Object. </summary>
        public class Any : ObjectDomain
        {
            public override ObjectDomains DomainType => ObjectDomains.Any;
            public override bool ValidInAssetContext => true;
        }
        /// <summary> Allows only Asset Objects. (ScriptableObject, Prefab, Scene) </summary>
        public class Asset : ObjectDomain
        {
            public override ObjectDomains DomainType => ObjectDomains.Asset;
            public override bool ValidInAssetContext => true;
        }
        /// <summary> Allows only in-scene Objects. (Component, GameObject) </summary>
        public class Instance : ObjectDomain
        {
            public override ObjectDomains DomainType => ObjectDomains.Instance;
            public override bool ValidInAssetContext => false;
        }
        /// <summary> Allows only Prefab Asset Objects. </summary>
        public class Prefab : Asset
        {
            public override ObjectDomains DomainType => ObjectDomains.Prefab;
        }
        /// <summary> Allows only Scriptable Object Assets. </summary>
        public class ScriptableObject : Asset
        {
            public override ObjectDomains DomainType => ObjectDomains.ScriptableObject;
        }

        public static ObjectDomains GetDomain(Type domainType)
        {
            if (domainType == null) throw new ArgumentNullException(nameof(domainType));
            if (!typeof(ObjectDomain).IsAssignableFrom(domainType) || domainType.IsAbstract)
                throw new ArgumentException("Domain type must be a concrete ObjectWrapping.Domain type.", nameof(domainType));
            if (!(Activator.CreateInstance(domainType) is ObjectDomain domain))
                throw new ArgumentException($"Unable to create domain type '{domainType}'.", nameof(domainType));
            return ValidateDomain(domain.DomainType);
        }

        public static ObjectDomains GetContextDomain(UnityEngine.Object context)
        {
            if (context.GetType().IsAssignableTo<ScriptableObject>()) return ObjectDomains.Asset;
            else
            
#if UNITY_EDITOR
                return (UnityEditor.PrefabUtility.IsPartOfPrefabAsset(context) && !PrefabStageUtility.GetPrefabStage((context as Component).gameObject)) ? ObjectDomains.Asset : ObjectDomains.Instance;
#else
                return (context as Component).gameObject.scene.IsValid() ? ObjectDomains.Instance : ObjectDomains.Asset;
#endif
            
        }

        public static ObjectDomains ValidateDomain(ObjectDomains domain)
        {
            if (!Enum.IsDefined(typeof(ObjectDomains), domain))
                throw new ArgumentOutOfRangeException(nameof(domain), domain, "Unknown object wrapper domain.");
            return domain;
        }
    }

    public class ObjectDomainAttribute : ComponentDecoratorBase
    {
        public ObjectDomains domain;
        public ObjectDomainAttribute(ObjectDomains domain) => this.domain = domain;
        public ObjectDomainAttribute(Type type) => this.domain = ObjectDomain.GetDomain(type);
    }

    public enum ObjectDomains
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
