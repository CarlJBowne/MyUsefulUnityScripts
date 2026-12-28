using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;
using System.Linq;
using SLS.Singletons;
using Unity.VisualScripting;
using System.Collections;
using SLS.ListUtilities;




#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;
using SLS.EditorUtilities;
#endif

namespace SLS.ObjectUtilities
{
    public static class ComponentDecorators
    {
        public static void Reset(MonoBehaviour target) => target.ResetComponents();

        /// <summary>
        /// Resets all Decorated components; those with the following attributes.
        /// <br/><see cref="GetButtonAttribute"/>,
        /// <see cref="HeaderComponentAttribute"/>,
        /// <see cref="RequiredAttribute"/>,
        /// <see cref="InlineComponentAttribute"/>,
        /// </summary>
        /// <param name="target"></param>
        public static void ResetComponents(this UnityEngine.Object target)
        {
            if (target == null) throw new ArgumentNullException(nameof(target));

            ObjectDomain ContextDomain = ObjectDomains.GetContextDomain(target);

            BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.FlattenHierarchy;
            FieldInfo[] fields = target.GetType().GetFields(flags).Where(IsFieldResetable).ToArray();

            foreach (FieldInfo field in fields) ResetComponentReference(field, target, ContextDomain);

#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(target);
#endif
        }
        static void ResetComponentReference(FieldInfo field, UnityEngine.Object target, ObjectDomain ContextDomain = ObjectDomain.Any)
        {
            if (ContextDomain is ObjectDomain.Any) ContextDomain = ObjectDomains.GetContextDomain(target);

            GetButtonAttribute getAtt = field.GetCustomAttributeInFrontOrBack<GetButtonAttribute>();
            RequiredAttribute requiredAtt = field.GetCustomAttributeInFrontOrBack<RequiredAttribute>();
            InlineComponentAttribute inlineAtt = field.GetCustomAttributeInFrontOrBack<InlineComponentAttribute>();
            ObjectDomainAttribute domainAtt = field.GetCustomAttributeInFrontOrBack<ObjectDomainAttribute>();

            GetterAddBehavior addBehavior = requiredAtt != null
                ? GetterAddBehavior.AutoAdd
                : GetterAddBehavior.DontAdd;

            if (getAtt == null && requiredAtt == null && inlineAtt == null) return;

            bool isFull = false;

            if (field.FieldType.IsAssignableTo<UnityEngine.Object>()) isFull = ResetDirectReference();
            else if (field.FieldType.IsAssignableTo<IObjectWrapper>()) isFull = ResetObjectWrapper();
            else if (field.FieldType.IsAssignableTo(typeof(List<>))) isFull = ResetNormalList();
            else if (field.FieldType.IsAssignableTo(typeof(ListWrapper<>))) isFull = ResetListWrapper();
            else return;

            bool ResetDirectReference()
            {
                UnityEngine.Object value = field.GetValue(target) as UnityEngine.GameObject;
                if (value == null && GetterWizard(field.FieldType, out GetterWizard wiz) && wiz.Get(target, out value))
                    field.SetValue(target, value);
                return value != null;
            }
            bool ResetObjectWrapper()
            {
                IObjectWrapper value = field.GetValue(target) as IObjectWrapper;
                if (value != null && value.serializedObject != null) return true;

                CreateIfNull(ref value);

                if (GetterWizard(field.FieldType, out var wiz) && wiz.Get(target, out UnityEngine.Object result)) value.TrySet(result);
                return value.serializedObject != null;
            }
            bool ResetNormalList()
            {
                IList value = field.GetValue(target) as IList;

                if ((value == null || value.Count == 0) &&
                    GetterWizard(field.FieldType, out var wiz) && wiz.Get(target, out List<UnityEngine.Object> result))
                {
                    value = result;
                    field.SetValue(target, result);
                }

                return value.Count > 0;
            }
            bool ResetListWrapper()
            {
                IWrappedList value = field.GetValue(target) as IWrappedList;
                CreateIfNull(ref value);

                if (GetterWizard(field.FieldType, out var wiz) && wiz.Get(target, out List<UnityEngine.Object> result))
                    value.TryPopulate(result);

                return value.Count > 0;
            }

            void CreateIfNull<T>(ref T value) where T : class
            {
                if (value == null)
                {
                    value = Activator.CreateInstance(field.FieldType) as T;
                    field.SetValue(target, value);
                }
            }
            bool GetterWizard(Type targetType, out GetterWizard wiz)
            {
                wiz = new()
                {
                    TargetType = targetType,
                    TargetDomain = domainAtt?.domain ?? default,
                    OverrideAttribute = getAtt,
                    AddBehavior = addBehavior,
                    ContextDomain = ContextDomain,
                };
                return wiz.Valid;
            }
        }

        static bool IsFieldResetable(FieldInfo f)
        {
            if (!IsSerializedField(f)) return false;
            if (f.GetCustomAttributeInFrontOrBack<HeaderComponentAttribute>() != null) return false;
            if (f.GetCustomAttributeInFrontOrBack<GetButtonAttribute>() != null) return false;
            if (f.GetCustomAttributeInFrontOrBack<InlineComponentAttribute>() != null) return false;
            if (f.GetCustomAttributeInFrontOrBack<HideComponentAttribute>() != null) return false;
            if (f.GetCustomAttributeInFrontOrBack<RequiredAttribute>() != null) return false;
            if (f.FieldType.IsAssignableTo<UnityEngine.Object>()) return true;
            if (f.FieldType.IsAssignableTo<IObjectWrapper>()) return true;
            if (f.FieldType.IsAssignableTo(typeof(List<>))) return true;
            if (f.FieldType.IsAssignableTo(typeof(ListWrapper<>))) return true;
            return false;
        }

        static bool IsSerializedField(FieldInfo field)
        {
            return !field.IsStatic && !field.IsNotSerialized &&
                (field.IsPublic || field.GetCustomAttributeInFrontOrBack<SerializeField>() != null ||
                 field.GetCustomAttributeInFrontOrBack<SerializeReference>() != null);
        }
    }

    /// <summary>
    /// Places this field into a custom header on any <see cref="MonoBehaviour"/>
    /// </summary>
    public class HeaderComponentAttribute : PropertyAttribute
    {
        public HeaderComponentAttribute() : base(true) => order = 30;

        public static void Reset(UnityEngine.Object target) => target.ResetComponents();
    }

    /// <summary>
    /// Adds a GetButton to this propertyDrawer for this Component. When clicked, it will attempt to acquire the component via a default or customized getter wizard. <br/>
    /// Basic Get Button functionality is also provided on <see cref="InlineComponentAttribute"/> and <see cref="HeaderComponentAttribute"/>, add this attribute for customization.
    /// </summary>
    public class GetButtonAttribute : PropertyAttribute
    {
        public GetterOverrides Type;
        public string Data;
        public GetButtonAttribute() : base(true) => order = 60;
        public GetButtonAttribute(GetterOverrides type, string path) : base(true)
        {
            Type = type;
            Data = path;
            order = 60;
        }
        public GetButtonAttribute(string fullOverride) : base(true)
        {
            order = 60;
            if (fullOverride.Contains("method:"))
            {
                Data = fullOverride.Replace("method:", "");
                Type = GetterOverrides.Method;
                return;
            }
            if (fullOverride.Contains("child:"))
            {
                Data = fullOverride.Replace("child:", "");
                Type = GetterOverrides.Child;
                return;
            }
            if (fullOverride.Contains("search:"))
            {
                Data = fullOverride.Replace("search:", "");
                Type = GetterOverrides.Search;
                return;
            }
            if (fullOverride.Contains("resources:"))
            {
                Data = fullOverride.Replace("resources:", "");
                Type = GetterOverrides.Resource;
                return;
            }
#if ADDRESSABLES_INSTALLED
                if (fullOverride.Contains("addressable:"))
                {
                    Data = fullOverride.Replace("addressable:", "");
                    Type = GetterOverrides.Addressable;
                    return;
                }
#endif
            if (fullOverride.Contains("project:"))
            {
                Data = fullOverride.Replace("project:", "");
                Type = GetterOverrides.Project;
                return;
            }
            throw new Exception("Invalid Override Definition");

        }
    }

    /// <summary>
    /// Marks this Component as required for Component Headers and Get Buttons.
    /// </summary>
    public class RequiredAttribute : PropertyAttribute { }

    /// <summary>
    /// Automatically hides the component this field references from the inspector. <br/>
    /// Requires use of <see cref="ComponentDecorators.Reset(MonoBehaviour)"/>
    /// </summary>
    public class HideComponentAttribute : PropertyAttribute
    {
        public HideComponentAttribute(bool allowUnHide = false) : base()
        {
            this.allowUnHide = allowUnHide;
            order = 40;
        }

        public bool allowUnHide { get; private set; }
    }

    /// <summary>
    /// Displays the field as a sub-inspector inside of this inspector within a foldout. <br/>
    /// </summary>
    public class InlineComponentAttribute : PropertyAttribute
    {
        public InlineComponentAttribute(bool lockReferenceField = false) : base()
        {
            this.lockReferenceField = lockReferenceField;
            order = 40;
        }

        public bool lockReferenceField { get; private set; }
    }
}
