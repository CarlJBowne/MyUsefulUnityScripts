using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace SLS.ObjectUtilities
{
    /// <summary>
    /// Base type for Domains to allow objects from.
    /// </summary>
    public abstract class ObjectDomain
    {
        public abstract ObjectDomains DomainType { get; }

        /// <summary> Allows any Unity Object. </summary>
        public class Any : ObjectDomain { public override ObjectDomains DomainType => ObjectDomains.Any; }
        /// <summary> Allows only Asset Objects. (ScriptableObject, Prefab, Scene) </summary>
        public class Asset : ObjectDomain { public override ObjectDomains DomainType => ObjectDomains.Asset; }
        /// <summary> Allows only in-scene Objects. (Component, GameObject) </summary>
        public class Instance : ObjectDomain { public override ObjectDomains DomainType => ObjectDomains.Instance; }
        /// <summary> Allows only Prefab Asset Objects. </summary>
        public class Prefab : ObjectDomain { public override ObjectDomains DomainType => ObjectDomains.Prefab; }
        /// <summary> Allows only Scriptable Object Assets. </summary>
        public class ScriptableObject : ObjectDomain { public override ObjectDomains DomainType => ObjectDomains.ScriptableObject; }

        public static ObjectDomains GetDomain(Type domainType)
        {
            if (domainType == null) throw new ArgumentNullException(nameof(domainType));
            if (!typeof(ObjectDomain).IsAssignableFrom(domainType) || domainType.IsAbstract)
                throw new ArgumentException("Domain type must be a concrete ObjectWrapping.Domain type.", nameof(domainType));
            if (!(Activator.CreateInstance(domainType) is ObjectDomain domain))
                throw new ArgumentException($"Unable to create domain type '{domainType}'.", nameof(domainType));
            return ValidateDomain(domain.DomainType);
        }

        public static ObjectDomains ValidateDomain(ObjectDomains domain)
        {
            if (!Enum.IsDefined(typeof(ObjectDomains), domain))
                throw new ArgumentOutOfRangeException(nameof(domain), domain, "Unknown object wrapper domain.");
            return domain;
        }
    }

    public class DomainAttribute : PropertyAttribute
    {
        public ObjectDomains domain;
        public DomainAttribute(ObjectDomains domain) => this.domain = domain;
        public DomainAttribute(Type type) => this.domain = ObjectDomain.GetDomain(type);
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
