using System;
using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UIElements;
using UnityEditor.Experimental.GraphView;
using SLS.EditorUtilities;



#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.UIElements;
#endif

namespace SLS.ObjectUtilities
{
    /// <summary>
    /// An active <see cref="ObjectPool"/> in the game's memory, can be attached directly to a behavior or the GlobalPool.
    /// Updated to work with the new Utilities.Spawnable API.
    /// </summary>
    [System.Serializable, Inspectable]
    public class ObjectPool
    {
        [field: SerializeField] public string name { protected set; get; }
        [SerializeField] SpawnablePrefab prefabWrapper;
        [SerializeField, HideInInspector, FormerlySerializedAs("<prefab>k__BackingField")] Spawnable legacyPrefab;
        public SpawnablePrefab prefab
        {
            get
            {
                if (prefabWrapper == null && legacyPrefab != null)
                    prefabWrapper = new SpawnablePrefab(legacyPrefab.gameObject);
                return prefabWrapper;
            }
            protected set => prefabWrapper = value;
        }
        [field: SerializeField] public int initialSize { protected set; get; } = 5;
        [field: SerializeField] public bool canGrow { protected set; get; } = true;
        [field: SerializeField] public float autoDisableTime { protected set; get; } = -1;
        [field: SerializeField] public Transform parentOverride { protected set; get; }
        [field: SerializeField] public bool orphanOnDestroy { protected set; get; } = false;

        //Data
        [field: NonSerialized] public readonly List<Spawnable> poolList = new();
        public int activeObjects { get; protected set; } = 0;
        public int currentIndex { get; protected set; } = 0;
        public bool initialized { get; protected set; } = false;
        public bool initializing { get; protected set; } = false;
        public int pooledObjects => poolList.Count;
        public Transform poolParent => parentOverride != null ? parentOverride : DefaultPoolParent;
        public static Transform DefaultPoolParent;

        //Customizable Callbacks
        public Action<ObjectPool> onInitialize;
        public Action<Spawnable> onCreateInstance;
        public Action<Spawnable> onPreInstanceEnable;
        public Action<Spawnable> onInstanceDisable;
        public Action onFailedPump;

        public static ObjectPool NEW(SpawnablePrefab prefab, int initialSize = 5, bool canGrow = true, float autoDisableTime = -1, Transform poolParentOverride = null, bool orphanOnDestroy = false)
        {
            ObjectPool This = new();
            This.prefab = prefab;
            This.initialSize = Math.Max(0, initialSize);
            This.canGrow = canGrow;
            This.autoDisableTime = autoDisableTime;
            This.parentOverride = poolParentOverride;
            This.orphanOnDestroy = orphanOnDestroy;
            return This;
        }

        public static ObjectPool NEW(Spawnable prefab, int initialSize = 5, bool canGrow = true, float autoDisableTime = -1, Transform poolParentOverride = null, bool orphanOnDestroy = false) =>
            NEW(prefab != null ? new SpawnablePrefab(prefab.gameObject) : null, initialSize, canGrow, autoDisableTime, poolParentOverride, orphanOnDestroy);

        public virtual void Initialize(bool Instant = false)
        {
            if (initialized || initializing) return;
            if (Instant)
            {
                initializing = true;
                for (int i = 0; i < initialSize; i++) NewInstance();
                CompleteInitialization();
            }
            else
            {
                initializing = true;
                InitializeEnum().Begin();
            }
        }

        protected virtual IEnumerator InitializeEnum()
        {
            initializing = true;
            yield return NewInstanceEnum(initialSize);
            CompleteInitialization();
        }

        void CompleteInitialization()
        {
            initialized = true;
            initializing = false;
            currentIndex = pooledObjects - 1;
            onInitialize?.Invoke(this);
        }

        protected virtual Spawnable CreatePooledInstance() => prefab != null ? prefab.Instantiate(poolParent) : null;

        protected virtual Spawnable NewInstance()
        {
            if (prefab == null || !prefab.TryResolve()) return null;
            Spawnable poolable = CreatePooledInstance();
            AfterNewInstance(poolable);
            return poolable;
        }

        protected virtual IEnumerator NewInstanceEnum(int count = 1)
        {
            if (prefab == null || !prefab.TryResolve()) yield break;

            for (int i = 0; i < count; i++)
            {
                AfterNewInstance(CreatePooledInstance());
                if (i % 4 == 1) yield return null;
            }

            yield return null;
        }

        protected virtual void AfterNewInstance(Spawnable newInstance)
        {
            if (newInstance == null) return;

            // Register with pool list
            poolList.Add(newInstance);
            onCreateInstance?.Invoke(newInstance);

            // Maintain activeObjects count via spawnable's events.
            // onActivate increments, onDeactivate decrements and notifies onInstanceDisable.
            newInstance.onActivate += () => activeObjects++;

            newInstance.onDeactivate += () =>
            {
                activeObjects = Math.Max(0, activeObjects - 1);
                onInstanceDisable?.Invoke(newInstance);
            };

            if (newInstance.Active) newInstance.Despawn();
        }



        public void Update(float delta)
        {
            if (autoDisableTime <= 0) return;
            float currentTime = Time.time;
            for (int i = 0; i < poolList.Count; i++)
            {
                Spawnable spawnable = poolList[i];
                if (spawnable != null && !spawnable.Ready && spawnable.spawnTime + autoDisableTime <= currentTime)
                    spawnable.Despawn();
            }
        }

        protected void IncrementSelection()
        {
            if (pooledObjects == 0)
            {
                currentIndex = 0;
                return;
            }
            currentIndex = (currentIndex + 1) % pooledObjects;
        }

        int FindReadyInstance()
        {
            int count = poolList.Count;
            if (count == 0) return -1;
            int start = currentIndex >= 0 && currentIndex < count ? currentIndex : count - 1;
            for (int offset = 1; offset <= count; offset++)
            {
                int index = (start + offset) % count;
                if (poolList[index] != null && poolList[index].Ready)
                {
                    currentIndex = index;
                    return index;
                }
            }
            return -1;
        }

        protected virtual Spawnable GetReadyInstance()
        {
            if (FindReadyInstance() >= 0) return poolList[currentIndex];
            if (!canGrow) return null;
            Spawnable newInstance = NewInstance();
            if (newInstance != null) currentIndex = poolList.Count - 1;
            return newInstance;
        }

        public Spawnable Pump(Placement placement)
        {
            if (!initialized && !initializing) Initialize(Instant: true);

            Spawnable instance = GetReadyInstance();
            if (instance != null && instance.Ready)
            {
                onPreInstanceEnable?.Invoke(instance);
                instance.Spawn(placement);
                return instance;
            }
            else
            {
                onFailedPump?.Invoke();
                return null;
            }
        }
        public bool Pump(out Spawnable result, Placement placement)
        {
            result = Pump(placement);
            return result != null;
        }

        public void Pump(Action<Spawnable> result, Placement placement)
        {
            Enum().Begin();
            IEnumerator Enum()
            {
                if (!initialized)
                {
                    if (initializing)
                    {
                        while (initializing) yield return null;
                    }
                    else yield return InitializeEnum();
                }

                Spawnable instance = FindReadyInstance() >= 0 ? poolList[currentIndex] : null;
                if (instance == null && canGrow)
                {
                    int countBeforeGrowth = poolList.Count;
                    yield return NewInstanceEnum(1);
                    if (poolList.Count > countBeforeGrowth)
                    {
                        currentIndex = poolList.Count - 1;
                        instance = poolList[currentIndex];
                    }
                }

                if (instance != null && instance.Ready)
                {
                    onPreInstanceEnable?.Invoke(instance);
                    instance.Spawn(placement);
                    result?.Invoke(instance);
                }
                else
                {
                    onFailedPump?.Invoke();
                    result?.Invoke(null);
                }
            }
        }

        // Utility to destroy or disable through Spawnable API
        public static void DestroyOrDisable(GameObject subject)
        {
            Spawnable.DestroyOrDisable(subject);
        }


        public virtual void DisableAll()
        {
            foreach (Spawnable item in poolList) item.Despawn();
            activeObjects = 0;
            currentIndex = 0;
        }

        public virtual void Cleanup()
        {
            initialized = false;
            initializing = false;
            activeObjects = 0;
            currentIndex = 0;
            for (int i = poolList.Count - 1; i >= 0; i--)
            {
                Spawnable spawnable = poolList[i];
                if (spawnable == null) continue;
                if (orphanOnDestroy) spawnable.transform.SetParent(null, true);
                else UnityEngine.Object.Destroy(spawnable.gameObject);
            }
            poolList.Clear();
        }


#if UNITY_EDITOR
        [CustomPropertyDrawer(typeof(ObjectPool), true)]
        private class Editor : UnityEditor.PropertyDrawer
        {

            Foldout primaryFoldout;
            Label label;

            public override VisualElement CreatePropertyGUI(SerializedProperty property)
            {
                ObjectPool pool;
                if (fieldInfo.FieldType.GetGenericArgument(typeof(IList<>)) is not Type)
                    fieldInfo.GetAndActivate(property.serializedObject.targetObject, property, out pool);
                else
                    fieldInfo.GetAndActivateArrayElement(property.serializedObject.targetObject, property, out pool);
                _ = pool.prefab;

                VisualElement root = new();

                SerializedProperty initSizeProp = property.FindBackingFieldRelative(nameof(initialSize));


                primaryFoldout = new Foldout().AddTo(root, primaryFoldout =>
                {
                    primaryFoldout.text = property.displayName;
                    primaryFoldout.BindProperty(property);
                    label = primaryFoldout.Q<Label>(className: Foldout.textUssClassName);
                    label.style.unityTextAlign = TextAnchor.MiddleLeft;
                });

                new PropertyField(property.FindPropertyRelative(nameof(prefabWrapper)), "").AddTo(label, t =>
                {
                    t.style.unityTextAlign = TextAnchor.UpperLeft;
                    t.style.minWidth = Length.Percent(75);
                    t.style.alignSelf = Align.FlexEnd;
                });

                new TextField("Title").AddTo(primaryFoldout, t =>
                {
                    t.BindProperty(property.FindBackingFieldRelative(nameof(ObjectPool.name)));
                });
                new VisualElement().AddTo(primaryFoldout, t =>
                {
                    t.style.flexDirection = FlexDirection.Row;

                    new IntegerField("Initial Size").AddTo(t, t2 =>
                    {
                        t2.BindProperty(initSizeProp);
                        t2.style.flexGrow = 1;
                    });

                    SerializedProperty canGrowProp = property.FindBackingFieldRelative(nameof(canGrow));
                    Button toggle = null; toggle = new Button(() => UpdateCanGrow(!canGrowProp.boolValue)).AddTo(t);
                    {
                        toggle.text = "+";
                        toggle.style.flexShrink = 1;
                        toggle.style.width = 20;
                        toggle.style.unityTextAlign = TextAnchor.MiddleCenter;
                        toggle.style.marginRight = -2.5f;
                        //toggle.BindProperty(canGrowProp);
                        toggle.style.backgroundColor = canGrowProp.boolValue ? new(.4f, .6f, .4f) : Color.clear;
                    }
                    void UpdateCanGrow(bool value)
                    {
                        canGrowProp.boolValue = value;
                        canGrowProp.serializedObject.ApplyModifiedProperties();
                        toggle.style.backgroundColor = value ? new(.4f, .8f, .4f) : Color.clear;
                    }

                });

                new FloatField("Auto Disable Time").AddTo(primaryFoldout, t =>
                {
                    t.BindProperty(property.FindBackingFieldRelative(nameof(autoDisableTime)));
                });
                new ObjectField("Parent Transform").AddTo(primaryFoldout, p =>
                {
                    p.BindProperty(property.FindBackingFieldRelative(nameof(parentOverride)));
                    p.allowSceneObjects = true;
                    p.objectType = typeof(Transform);
                });
                new Toggle("Orphan On Pool Death").AddTo(primaryFoldout, t =>
                {
                    t.BindProperty(property.FindBackingFieldRelative(nameof(orphanOnDestroy)));
                });

                return root;
            }
        }
#endif
    }

    /// <summary>
    /// An active <see cref="ObjectPool"/> in the game's memory, with additional tracking for a <see cref="MonoBehaviour"/> <see cref="Type"/>, <see cref="T"/>.
    /// <br/> Can be attached directly to a behavior or the <see cref="GlobalPool"/>.
    /// </summary>
    /// <typeparam name="T">The <see cref="Type"/> to be tracked.</typeparam>
    [System.Serializable, Inspectable]
    public class ObjectPool<T> : ObjectPool where T : MonoBehaviour
    {
        public static ObjectPool<T> NEW(SpawnablePrefab<T> prefab, int initialSize = 5, bool canGrow = true, float autoDisableTime = -1, Transform poolParentOverride = null, bool orphanOnDestroy = false)
        {
            ObjectPool<T> This = new();
            This.prefab = prefab != null && prefab.PrefabObject != null ? new SpawnablePrefab(prefab.PrefabObject) : null;
            This.initialSize = Math.Max(0, initialSize);
            This.canGrow = canGrow;
            This.autoDisableTime = autoDisableTime;
            This.parentOverride = poolParentOverride;
            This.orphanOnDestroy = orphanOnDestroy;
            return This;
        }

        public static new ObjectPool<T> NEW(SpawnablePrefab prefab, int initialSize = 5, bool canGrow = true, float autoDisableTime = -1, Transform poolParentOverride = null, bool orphanOnDestroy = false)
        {
            ObjectPool<T> This = new();
            This.prefab = prefab;
            This.initialSize = Math.Max(0, initialSize);
            This.canGrow = canGrow;
            This.autoDisableTime = autoDisableTime;
            This.parentOverride = poolParentOverride;
            This.orphanOnDestroy = orphanOnDestroy;
            return This;
        }

        public static new ObjectPool<T> NEW(Spawnable prefab, int initialSize = 5, bool canGrow = true, float autoDisableTime = -1, Transform poolParentOverride = null, bool orphanOnDestroy = false) =>
            NEW(prefab != null ? new SpawnablePrefab<T>(prefab.gameObject) : null, initialSize, canGrow, autoDisableTime, poolParentOverride, orphanOnDestroy);

        protected override Spawnable CreatePooledInstance()
        {
            if (prefab == null || prefab.PrefabObject == null) return null;
            return new SpawnablePrefab<T>(prefab.PrefabObject).Instantiate(poolParent).Spawnable;
        }

        public new T Pump(Placement placement)
        {
            Spawnable spawnable = base.Pump(placement);
            return spawnable != null ? spawnable.GetComponent<T>() : null;
        }

        public Spawnable PumpBase(Placement placement) => base.Pump(placement);

        public bool Pump(out T result, Placement placement)
        {
            result = Pump(placement);
            return result != null;
        }

        public bool Pump(out Spawnable resultP, out T resultT, Placement placement)
        {
            bool result = base.Pump(out resultP, placement);
            resultT = resultP != null ? resultP.GetComponent<T>() : null;
            return result;
        }

        public void Pump(Action<Spawnable, T> result, Placement placement) =>
            base.Pump(spawnable => result?.Invoke(spawnable, spawnable != null ? spawnable.GetComponent<T>() : null), placement);

        public T GetCurrentIndexComponent() =>
            currentIndex >= 0 && currentIndex < poolList.Count && poolList[currentIndex] != null
                ? poolList[currentIndex].GetComponent<T>()
                : null;

    }
}