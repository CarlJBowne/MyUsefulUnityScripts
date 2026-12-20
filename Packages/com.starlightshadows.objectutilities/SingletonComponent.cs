using System;
using System.Collections.Generic;
using System.Text;
using SLS.Singletons;
using UnityEngine;
using static SLS.Singletons.Singleton;

namespace SLS.ObjectUtilities
{
    /// <summary>
    /// Base helper for MonoBehaviour-based singletons.
    /// Inherit from `Singleton.MonoBehaviour&lt;YourType&gt;` to gain automatic registration on Awake/OnDestroy.
    /// </summary>
    /// <typeparam name="T">The concrete type inheriting this base class (the singleton type).</typeparam>
    public abstract class SingletonComponent<T> : MonoBehaviour where T : class
    {
        /// <summary>
        /// Backing field for the late object singleton instance.
        /// </summary>
        static readonly Singleton<T> S = new();

        /// <summary>
        /// Gets the registered singleton instance, attempting any configured creation paths if necessary.
        /// </summary>
        public static T Get => S.Get;

        /// <summary>
        /// Whether an instance of this Singleton Type is Active.
        /// </summary>
        public static bool Active => S.Active;

        /// <summary>
        /// Attempts to get the currently registered singleton instance.
        /// </summary>
        /// <param name="instance">Out parameter that receives the instance if present.</param>
        /// <returns>True if an instance is present; otherwise false.</returns>
        public static bool TryGet(out T instance) => S.TryGet(out instance);


        /// <summary>
        /// Unity Awake callback - registers this instance as the singleton when possible. If another instance is already registered,
        /// this GameObject will be destroyed.
        /// </summary>
        private void Awake()
        {
            OperationMessage result = S.Register(this as T);
            if (result == OperationMessage.AlreadyRegistered)
            {
                Destroy(gameObject);
                return;
            }
            OnInit();
        }

        /// <summary>
        /// Unity OnDestroy callback - unregisters this instance if it is the registered singleton.
        /// </summary>
        private void OnDestroy()
        {
            OperationMessage res = S.Deregister(this as T);
            if (res == OperationMessage.NotRegisteredInstance) return;
            OnDeInit();
        }

        /// <summary>
        /// Called after this instance has been successfully registered as the singleton. Override to perform initialization.
        /// </summary>
        protected virtual void OnInit() { }

        /// <summary>
        /// Called after this instance has been successfully unregistered as the singleton. Override to perform cleanup.
        /// </summary>
        protected virtual void OnDeInit() { }
    }
}
