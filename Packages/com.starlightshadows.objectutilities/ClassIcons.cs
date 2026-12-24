using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using static PlasticGui.WorkspaceWindow.Items.ExpandedTreeNode;

namespace SLS.ObjectUtilities
{
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface)]
    public class ClassIconAttribute : Attribute
    {
        public ClassIconAttribute(string path) => this.path = path;
        public string path;
#if UNITY_EDITOR
        public Texture2D Get() => UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(path);

        public static bool Try(Type type, out Texture2D result)
        {
            result = null;

            if(type.GetCustomAttribute<ClassIconAttribute>(true) is ClassIconAttribute att) result = att.Get();
            else if (manualIconDefs.ContainsKey(type)) result = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(manualIconDefs[type]);
            return result != null;
        }

        private static Dictionary<Type, string> manualIconDefs = new()
        {
            {typeof(Collider), "Packages/com.starlightshadows.objectutilities/Editor/Icons/UnknownColliderIcon.png" },
            {typeof(Collider2D), "Packages/com.starlightshadows.objectutilities/Editor/Icons/UnknownCollider2DIcon.png" },
            {typeof(List<>), "Packages/com.starlightshadows.objectutilities/Editor/Icons/NativeListIcon.png" }
        };

        public static bool GetTextureUtility(Type type, object obj, out Texture2D result)
        {
            if (obj != null) type = obj.GetType();
            if (Try(type, out result)) return true;
            else
            {
                result = EditorGUIUtility.ObjectContent(null, type)?.image as Texture2D;
                return result != null;
            }
        }
#endif
    }
}
