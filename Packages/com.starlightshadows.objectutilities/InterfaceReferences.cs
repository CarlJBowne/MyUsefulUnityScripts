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
    [System.Serializable]
    public class Interface<T> : ObjectWrapper<T, ObjectWrapping.Any> where T : class { }
    [System.Serializable]
    public class Interface<T, D> : ObjectWrapper<T, D> where T : class where D : ObjectWrapping.Domain { }

    public static class Xtensions_InterfaceObjects
    {
        public static List<T> GetInterfaces<T>(this GameObject go) where T : class
        {
            var list = new List<T>();
            foreach (var item in go.GetComponents(typeof(T))) list.Add(item as T);
            return list;
        }
        public static List<T> GetInterfacesInChildren<T>(this GameObject go) where T : class
        {
            var list = new List<T>();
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