using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

namespace SLS.ObjectUtilities
{
    [System.Serializable]
    public class Prefab : ObjectWrapper<GameObject, ObjectDomains.Prefab>
    {
        public Prefab() { }

        public Prefab(GameObject existingInstance) => TrySet(existingInstance);

        // Tries to ensure Value is resolved (Editor only or if addressable/other runtime resolver registered).
        public bool TryResolve()
        {
            if (Value != null) return true;

            // If Addressables are used in your project you could resolve here using Addressables.LoadAssetAsync<GameObject>(addressableKey)
            return false;
        }

        // Synchronous instantiate (returns GameObject)
        public GameObject Instantiate(Transform parent = null)
        {
            if (!TryResolve())
            {
                Debug.LogError("Prefab.Instantiate: cannot resolve prefab asset.");
                return null;
            }
            return UnityEngine.Object.Instantiate(Value, parent);
        }

        public GameObject Instantiate(Vector3 position, Quaternion rotation = default, Transform parent = null)
        {
            if (!TryResolve())
            {
                Debug.LogError("Prefab.Instantiate: cannot resolve prefab asset.");
                return null;
            }
            return UnityEngine.Object.Instantiate(Value, position, rotation, parent);
        }

        // Async wrappers preserve behavior of Unity's InstantiateAsync which returns an AsyncInstantiateOperation-like type in your project.
        // This file keeps the same return type used previously in your project (AsyncInstantiateOperation).
        public AsyncInstantiateOperation InstantiateAsync(Transform parent = null)
        {
            if (!TryResolve())
            {
                Debug.LogError("Prefab.InstantiateAsync: cannot resolve prefab asset.");
                return null;
            }
            return UnityEngine.Object.InstantiateAsync(Value, parent);
        }

        public AsyncInstantiateOperation InstantiateAsync(Vector3 position, Quaternion rotation = default, Transform parent = null)
        {
            if (!TryResolve())
            {
                Debug.LogError("Prefab.InstantiateAsync: cannot resolve prefab asset.");
                return null;
            }

            var op = UnityEngine.Object.InstantiateAsync(Value, parent);
            op.completed += _ =>
            {
                // Ensure correct transform for created instance(s)
                if (op.Result != null && op.Result.Length > 0)
                    op.Result[0].transform.SetPositionAndRotation(position, rotation);
            };
            return op;
        }

        // Instantiate many (sync/async)
        public AsyncInstantiateOperation InstantiateMany(int count, Transform parent = null)
        {
            if (!TryResolve())
            {
                Debug.LogError("Prefab.InstantiateMany: cannot resolve prefab asset.");
                return null;
            }
            return UnityEngine.Object.InstantiateAsync(Value, count, parent);
        }

        public AsyncInstantiateOperation InstantiateMany(int count, Vector3 position, Quaternion rotation = default, Transform parent = null)
        {
            if (!TryResolve())
            {
                Debug.LogError("Prefab.InstantiateMany: cannot resolve prefab asset.");
                return null;
            }
            var op = UnityEngine.Object.InstantiateAsync(Value, count, parent);
            op.completed += _ =>
            {
                for (int i = 0; i < op.Result.Length; i++)
                    op.Result[i].transform.SetPositionAndRotation(position, rotation);
            };
            return op;
        }

        public static implicit operator bool(Prefab prefab) => prefab != null && prefab.TryResolve();
        //Something is wrong here.
        public static bool operator ==(Prefab prefab, GameObject gameObject) => prefab != (object)null && prefab.Value == gameObject;
        public static bool operator !=(Prefab prefab, GameObject gameObject) => prefab == (object)null || prefab.Value != gameObject;
        public override bool Equals(object obj) => base.Equals(obj);
        public override int GetHashCode() => base.GetHashCode();
        public override string ToString() => base.ToString();

#if UNITY_EDITOR
        // Editor helpers for editing the prefab asset contents directly.
        public GameObject editableObject { get; private set; } = null;
        public bool opened { get; private set; } = false;
        public string Path => PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(Value);

        public void Open()
        {
            if (opened) return;
            editableObject = PrefabUtility.LoadPrefabContents(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(Value));
            if (editableObject == null)
            {
                Debug.LogError($"Prefab.Open: failed to open prefab");
                return;
            }
            opened = true;
        }

        public void Close(bool withoutSaving = false)
        {
            if (!opened) return;
            if (!withoutSaving)
            {
                EditorSceneManager.MarkSceneDirty(editableObject.scene);
                PrefabUtility.SaveAsPrefabAsset(editableObject, PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(editableObject));
            }
            PrefabUtility.UnloadPrefabContents(editableObject);
            opened = false;
            editableObject = null;
        }

#endif

    }
    [System.Serializable]
    public class Prefab<T> : ObjectWrapper<T, ObjectDomains.Prefab> where T : class
    {
        GameObject ValueHolder => Value is Component component ? component.gameObject : null;

        public Prefab() { }

        public Prefab(GameObject existingInstance) => TrySet(existingInstance);

        public T PrefabComponent => Value;
        public GameObject PrefabObject => ValueHolder;

        // Tries to ensure Value is resolved (Editor only or if addressable/other runtime resolver registered).
        public bool TryResolve()
        {
            if (ValueHolder != null) return true;
            // If Addressables are used in your project you could resolve here using Addressables.LoadAssetAsync<GameObject>(addressableKey)
            return false;
        }

        // Synchronous instantiate (returns the requested component on the instance).
        public T Instantiate(Transform parent = null)
        {
            if (!TryResolve())
            {
                Debug.LogError("Prefab.Instantiate: cannot resolve prefab asset.");
                return null;
            }
            return UnityEngine.Object.Instantiate(ValueHolder, parent).GetComponent<T>();
        }

        public T Instantiate(Vector3 position, Quaternion rotation = default, Transform parent = null)
        {
            if (!TryResolve())
            {
                Debug.LogError("Prefab.Instantiate: cannot resolve prefab asset.");
                return null;
            }
            return UnityEngine.Object.Instantiate(ValueHolder, position, rotation, parent).GetComponent<T>();
        }

        // Async wrappers preserve behavior of Unity's InstantiateAsync which returns an AsyncInstantiateOperation-like type in your project.
        // This file keeps the same return type used previously in your project (AsyncInstantiateOperation).
        public AsyncInstantiateOperation InstantiateAsync(Transform parent = null)
        {
            if (!TryResolve())
            {
                Debug.LogError("Prefab.InstantiateAsync: cannot resolve prefab asset.");
                return null;
            }
            return UnityEngine.Object.InstantiateAsync(ValueHolder, parent);
        }

        public AsyncInstantiateOperation InstantiateAsync(Vector3 position, Quaternion rotation = default, Transform parent = null)
        {
            if (!TryResolve())
            {
                Debug.LogError("Prefab.InstantiateAsync: cannot resolve prefab asset.");
                return null;
            }

            var op = UnityEngine.Object.InstantiateAsync(ValueHolder, parent);
            op.completed += _ =>
            {
                // Ensure correct transform for created instance(s)
                if (op.Result != null && op.Result.Length > 0)
                    op.Result[0].transform.SetPositionAndRotation(position, rotation);
            };
            return op;
        }

        // Instantiate many (sync/async)
        public AsyncInstantiateOperation InstantiateMany(int count, Transform parent = null)
        {
            if (!TryResolve())
            {
                Debug.LogError("Prefab.InstantiateMany: cannot resolve prefab asset.");
                return null;
            }
            return UnityEngine.Object.InstantiateAsync(ValueHolder, count, parent);
        }

        public AsyncInstantiateOperation InstantiateMany(int count, Vector3 position, Quaternion rotation = default, Transform parent = null)
        {
            if (!TryResolve())
            {
                Debug.LogError("Prefab.InstantiateMany: cannot resolve prefab asset.");
                return null;
            }
            var op = UnityEngine.Object.InstantiateAsync(ValueHolder, count, parent);
            op.completed += _ =>
            {
                for (int i = 0; i < op.Result.Length; i++)
                    op.Result[i].transform.SetPositionAndRotation(position, rotation);
            };
            return op;
        }

        public static implicit operator bool(Prefab<T> prefab) => prefab != null && prefab.TryResolve();
        //Something is wrong here.
        public static bool operator ==(Prefab<T> prefab, T gameObject) => prefab != (object)null && prefab.Value == gameObject;
        public static bool operator !=(Prefab<T> prefab, T gameObject) => prefab == (object)null || prefab.Value != gameObject;
        public override bool Equals(object obj) => base.Equals(obj);
        public override int GetHashCode() => base.GetHashCode();
        public override string ToString() => base.ToString();

#if UNITY_EDITOR
        // Editor helpers for editing the prefab asset contents directly.
        public GameObject editableObject { get; private set; } = null;
        public bool opened { get; private set; } = false;
        public string Path => PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(ValueHolder);


        public void Open()
        {
            if (opened) return;
            editableObject = PrefabUtility.LoadPrefabContents(Path);
            if (editableObject == null)
            {
                Debug.LogError($"Prefab.Open: failed to open prefab");
                return;
            }
            opened = true;
        }

        public void Close(bool withoutSaving = false)
        {
            if (!opened) return;
            if (!withoutSaving)
            {
                EditorSceneManager.MarkSceneDirty(editableObject.scene);
                PrefabUtility.SaveAsPrefabAsset(editableObject, Path);
            }
            PrefabUtility.UnloadPrefabContents(editableObject);
            opened = false;
            editableObject = null;
        }

#endif
    }

    [System.Serializable]
    public class SpawnablePrefab : Prefab<Spawnable>
    {
        public SpawnablePrefab() { }
        public SpawnablePrefab(GameObject existingInstance) : base(existingInstance) { }

        public new Spawnable Instantiate(Transform parent = null)
        {
            if (!TryResolve())
            {
                Debug.LogError("SpawnablePrefab.Instantiate: cannot resolve prefab asset.");
                return null;
            }
            return Spawnable.Instantiate(PrefabObject, parent);
        }

        public new Spawnable Instantiate(Vector3 position, Quaternion rotation = default, Transform parent = null)
        {
            Spawnable instance = Instantiate(parent);
            if (instance != null) instance.transform.SetPositionAndRotation(position, rotation);
            return instance;
        }
    }

    [System.Serializable]
    public class SpawnablePrefab<T> : Prefab<T> where T : Component
    {
        public SpawnablePrefab() { }
        public SpawnablePrefab(GameObject existingInstance) : base(existingInstance) { }

        public Spawnable PrefabSpawnable => PrefabObject != null ? PrefabObject.GetComponent<Spawnable>() : null;

        public override bool TryGetTarget(UnityEngine.Object value, out UnityEngine.Object target)
        {
            if (!base.TryGetTarget(value, out target)) return false;
            GameObject prefabObject = target is Component component ? component.gameObject : null;
            if (prefabObject != null && prefabObject.GetComponent<Spawnable>() != null) return true;
            target = null;
            return false;
        }

        public new SpawnablePrefabInstance<T> Instantiate(Transform parent = null)
        {
            if (!TryResolve())
            {
                Debug.LogError("SpawnablePrefab.Instantiate: cannot resolve prefab asset.");
                return default;
            }
            return CreateInstance(SLS.ObjectUtilities.Spawnable.Instantiate(PrefabObject, parent));
        }

        public new SpawnablePrefabInstance<T> Instantiate(Vector3 position, Quaternion rotation = default, Transform parent = null)
        {
            SpawnablePrefabInstance<T> instance = Instantiate(parent);
            if (instance.Spawnable != null) instance.Spawnable.transform.SetPositionAndRotation(position, rotation);
            return instance;
        }

        SpawnablePrefabInstance<T> CreateInstance(Spawnable spawnable)
        {
            T component = spawnable != null ? spawnable.GetComponent<T>() : null;
            if (spawnable == null || component == null)
            {
                if (spawnable != null) UnityEngine.Object.Destroy(spawnable.gameObject);
                throw new InvalidOperationException($"Instantiated prefab '{PrefabObject.name}' is missing required component '{typeof(T).Name}' or '{nameof(Spawnable)}'.");
            }
            return new SpawnablePrefabInstance<T>(spawnable, component);
        }
    }

    [System.Serializable]
    public readonly struct SpawnablePrefabInstance<T> where T : Component
    {
        public Spawnable Spawnable { get; }
        public T Component { get; }
        public GameObject GameObject => Spawnable != null ? Spawnable.gameObject : null;

        public SpawnablePrefabInstance(Spawnable spawnable, T component)
        {
            Spawnable = spawnable ?? throw new ArgumentNullException(nameof(spawnable));
            Component = component ?? throw new ArgumentNullException(nameof(component));
        }

        public static implicit operator T(SpawnablePrefabInstance<T> instance) => instance.Component;
    }

}
