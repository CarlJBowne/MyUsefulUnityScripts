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

            if (HardCodedIcons.Typed(t) is Texture2D manualAttempt) return manualAttempt;

            if (t.IsInterface) return HardCodedIcons.Interface;

            if (t.Is<UnityEngine.Object>()) return EditorGUIUtility.ObjectContent(null, t)?.image as Texture2D;

            return null;
        }
        public static Texture2D GetIcon(object o) => GetIcon(o.GetType());
        public static Texture2D GetIcon(Type t, object o) => (o != null) ? GetIcon(o) : GetIcon(t);
        public static Texture2D GetIcon(string path) => UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        public static void GetIcons(Type t, object value, out Texture2D main, out Texture2D secondary)
        {
            if (t.Is(typeof(IDictionary<,>)))
            {
                secondary = HardCodedIcons.Dictionary;
                GetIcons(t.GetGenericArguments(typeof(IDictionary<,>))[1], value, out main, out _);
            }
            else if (t.Is(typeof(IList<>)))
            {
                secondary = HardCodedIcons.List;
                GetIcons(t.GetGenericArguments(typeof(IList<>))[0], value, out main, out _);
            }
            else if (t.Is<IObjectWrapper>())
            {
                if (t.Is<Prefab>())
                {
                    main = GetIcon(t.Is(typeof(Prefab<>)) ? t.GetGenericArguments(typeof(Prefab<>))[0] : typeof(GameObject));
                    secondary = HardCodedIcons.Prefab;
                }
                else
                {
                    IObjectWrapper iDummy = Activator.CreateInstance(t) as IObjectWrapper;
                    main = GetIcon(iDummy.TargetType);
                    secondary = null;
                }
            }
            else if (t.Is(typeof(Polymorph.IPolyHolder<>)))
            {
                main = GetIcon(t.GetGenericArgument(typeof(Polymorph.IPolyHolder<>), 0));
                secondary = null;
            }
            else
            {
                main = GetIcon(t);
                secondary = null;
            }
        }

        public static class HardCodedIcons
        {
            public static Texture2D Interface => GetIcon("Packages/com.starlightshadows.objectutilities/Editor/Icons/InterfaceIcon.png");
            public static Texture2D List => GetIcon("Packages/com.starlightshadows.objectutilities/Editor/Icons/ListSubIcon.png");
            public static Texture2D Dictionary => GetIcon("Packages/com.starlightshadows.objectutilities/Editor/Icons/DictionarySubIcon.png");
            public static Texture2D UnknownCollider3D => GetIcon("Packages/com.starlightshadows.objectutilities/Editor/Icons/UnknownCollider3DIcon.png");
            public static Texture2D UnknownCollider2D => GetIcon("Packages/com.starlightshadows.objectutilities/Editor/Icons/UnknownCollider2DIcon.png");
            public static Texture2D Prefab => GetIcon("Packages/com.starlightshadows.objectutilities/Editor/Icons/PrefabSubIcon.png");
            public static Texture2D Typed(Type t) => manualIconDefs.TryGetValue(t, out string v) ? GetIcon(v) : null;
            public static Texture2D Typed<t>() => manualIconDefs.TryGetValue(typeof(t), out string v) ? GetIcon(v) : null;

            private static Dictionary<Type, string> manualIconDefs = new()
            {
                {typeof(Collider), "Packages/com.starlightshadows.objectutilities/Editor/Icons/UnknownCollider3DIcon.png" },
                {typeof(Collider2D), "Packages/com.starlightshadows.objectutilities/Editor/Icons/UnknownCollider2DIcon.png" },
            };
        }


    }

}
#endif
