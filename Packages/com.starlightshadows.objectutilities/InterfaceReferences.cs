using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;



#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.UIElements;
using SLS.ListUtilities.Editor;
using SLS.EditorUtilities;
#endif

namespace SLS.ObjectUtilities
{
    [Serializable]
    public class IObject<T, U> : IInterfaceObject where U : UnityEngine.Object where T : class
    {
        [SerializeField] U serial;

        public IObject() { }
        public IObject(T initValue) => Value = initValue;
        public IObject(U initValue) => Unity = initValue;

        public U Unity
        {
            get
            {
                if (serial == null) return null;
                if (serial is not U) return null;
                if (serial is not T) return null;
                return serial;
            }
            set
            {
                if (value is not U) return;
                if (value is not T) return;
                serial = value;
            }
        }
        public T Value
        {
            get
            {
                if (serial == null) return null;
                if (serial is not U) return null;
                if (serial is not T) return null;
                return serial as T;
            }
            set
            {
                if (value is not U) return;
                if (value is not T) return;
                serial = value as U;
            }
        }

        public Type Type => typeof(T);
        public Type UnityType => typeof(U);

        public static implicit operator T(IObject<T, U> source) => source.Value;
        public static implicit operator U(IObject<T, U> source) => source.Unity;
    }
    [Serializable]
    public class IList<T, U> : IList<T>, IInterfaceList where U : UnityEngine.Object where T : class
    {
        [SerializeField] List<U> serial;

        public Type Type => typeof(T);
        public Type UnityType => typeof(U);

        public T this[int i]
        {
            get => serial[i] as T;
            set => serial[i] = value as U;
        }

        public int Count => serial.Count;
        public bool IsReadOnly => false;

        public void Add(T item) => serial.Add(item as U);
        public void Add(U item) => serial.Add(item);

        public void Clear() => serial.Clear();
        public bool Contains(T item) => serial.Contains(item as U);
        public bool Contains(U item) => serial.Contains(item);
        public void CopyTo(T[] array, int arrayIndex) => serial.CopyTo(array.Cast<U>().ToArray(), arrayIndex);
        public IEnumerator<T> GetEnumerator() => serial.Cast<T>().GetEnumerator();
        public int IndexOf(T item) => serial.IndexOf(item as U);
        public void Insert(int index, U item) => serial.IndexOf(item, index);
        public void Insert(int index, T item) => serial.IndexOf(item as U, index);
        public bool Remove(U item) => serial.Remove(item);
        public bool Remove(T item) => serial.Remove(item as U);
        public void RemoveAt(int index) => serial.RemoveAt(index);
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        public List<T> Literal => serial.Cast<T>().ToList();
        public List<U> Unity => serial.Cast<U>().ToList();
    }

    public interface IInterfaceObject
    {
        Type Type { get; }
        Type UnityType { get; }

        public static Type FindInterfaceObjectType(Type fieldType, int genericArgumentIndex)
        {
            for (Type type = fieldType; type != null; type = type.BaseType)
            {
                if (type.IsGenericType &&
                    (type.GetGenericTypeDefinition() == typeof(IObject<,>) || type.GetGenericTypeDefinition() == typeof(IList<,>)))
                    return type.GetGenericArguments()[genericArgumentIndex];
            }

            throw new InvalidOperationException($"{fieldType} is not an {typeof(IObject<,>)} field.");
        }

        public static void ExtractTypes(Type fieldType, out Type unityType, out Type interfaceType)
        {
            if (!typeof(IInterfaceObject).IsAssignableFrom(fieldType)) throw new InvalidOperationException($"{fieldType} is not an {typeof(IInterfaceObject)} field.");

            for (Type type = fieldType; type != null; type = type.BaseType)
            {
                if (type.IsGenericType && (type.GetGenericTypeDefinition() == typeof(IObject<,>) || type.GetGenericTypeDefinition() == typeof(IList<,>)))
                {
                    interfaceType = type.GetGenericArguments()[0];
                    unityType = type.GetGenericArguments()[1];
                    return;
                }
            }
            throw new Exception("Unable to access type, for some unknown reason.");
        }
    }
    public interface IInterfaceList : IInterfaceObject { }

    [Serializable]
    public class IMono<T> : IObject<T, MonoBehaviour> where T : class { }
    [Serializable]
    public class IAsset<T> : IObject<T, ScriptableObject> where T : class { }
    [Serializable]
    public class IMonoList<T> : IList<T, MonoBehaviour> where T : class { }
    [Serializable]
    public class IAssetList<T> : IList<T, ScriptableObject> where T : class { }

    public static class Xtensions_InterfaceObjects
    {
        public static IMonoList<T> GetInterfaces<T>(this GameObject go) where T : class
        {
            var list = new IMonoList<T>();
            foreach (var item in go.GetComponents(typeof(T))) list.Add(item as T);
            return list;
        }
        public static IMonoList<T> GetInterfacesInChildren<T>(this GameObject go) where T : class
        {
            var list = new IMonoList<T>();
            foreach (var item in go.GetComponentsInChildren(typeof(T))) list.Add(item as T);
            return list;
        }
        public static void GetInterfacesForEditor(this GameObject go, Type T, Action<Component> adder)
        {
            foreach (var item in go.GetComponents(T)) adder(item);
        }
        public static void GetInterfacesInChildrenForEditor(this GameObject go, Type T, Action<Component> adder)
        {
            foreach (var item in go.GetComponentsInChildren(T)) adder(item);
        }

    }
}