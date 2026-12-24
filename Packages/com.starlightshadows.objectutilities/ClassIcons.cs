using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using SLS.ObjectUtilities;
using UnityEditor;
using UnityEngine;

namespace SLS.ObjectUtilities
{
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface)]
    public class ClassIconAttribute : Attribute
    {
        public ClassIconAttribute(string path) => this.path = path;
        public string path;
    }
}

#if UNITY_EDITOR
namespace SLS.ObjectUtilities.Editor
{
    public static class EditorIconUtility
    {
        public static Texture2D GetIcon(Type t)
        {
            if (t.GetCustomAttribute<ClassIconAttribute>(true) is ClassIconAttribute att && GetIcon(att.path) is Texture2D attAttempt) return attAttempt;

            if (t.IsGenericType && !t.IsGenericTypeDefinition) t = t.GetGenericTypeDefinition();

            if (manualIconDefs.TryGetValue(t, out string manualPath) && GetIcon(manualPath) is Texture2D manualAttempt) return manualAttempt;

            if (t.IsInterface) return GetIcon("Packages/com.starlightshadows.objectutilities/Editor/Icons/InterfaceIcon.png");

            if (t.Is<UnityEngine.Object>()) return EditorGUIUtility.ObjectContent(null, t)?.image as Texture2D;

            return null;
        }
        public static Texture2D GetIcon(object o) => GetIcon(o.GetType());
        public static Texture2D GetIcon(Type t, object o) => (o != null) ? GetIcon(o) : GetIcon(t);
        public static Texture2D GetIcon(string path) => UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        public static void GetIcons(Type t, out Texture2D main, out Texture2D secondary)
        {
            if (t.Is(typeof(IDictionary<,>)))
            {
                main = GetIcon(t.GetGenericArguments(typeof(IDictionary<,>))[1]);
                secondary = GetIcon("Packages/com.starlightshadows.objectutilities/Editor/Icons/DictionarySubIcon.png");
            }
            else if (t.Is(typeof(IList<>)))
            {
                main = GetIcon(t.GetGenericArguments(typeof(IList<>))[0]);
                secondary = GetIcon("Packages/com.starlightshadows.objectutilities/Editor/Icons/ListSubIcon.png");
            }
            else
            {
                main = GetIcon(t);
                secondary = null;
            }
        }


        private static Dictionary<Type, string> manualIconDefs = new()
        {
            {typeof(Collider), "Packages/com.starlightshadows.objectutilities/Editor/Icons/UnknownColliderIcon.png" },
            {typeof(Collider2D), "Packages/com.starlightshadows.objectutilities/Editor/Icons/UnknownCollider2DIcon.png" },
        };
    }

}
#endif
