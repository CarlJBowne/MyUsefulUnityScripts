using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;
using System.Linq;
using SLS.Singletons;
using Unity.VisualScripting;
using System.Collections;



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
        /// <br/><see cref="GetButtonAttribute"/>
        /// <br/><see cref="HeaderComponentAttribute"/>
        /// <br/><see cref="RequiredAttribute"/>
        /// <br/><see cref="InlineComponentAttribute"/>
        /// </summary>
        /// <param name="target"></param>
        public static void ResetComponents(this UnityEngine.Object target)
        {
            if (target == null) throw new ArgumentNullException(nameof(target));

            ObjectDomains ContextDomain = ObjectDomain.GetContextDomain(target);

            BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.FlattenHierarchy;
            FieldInfo[] fields = target.GetType().GetFields(flags).Where(f => IsSerializedField(f) && f.GetCustomAttributeInFrontOrBack<ComponentDecoratorBase>() != null).ToArray();

            foreach (FieldInfo field in fields)
            {
                GetButtonAttribute getAtt = field.GetCustomAttributeInFrontOrBack<GetButtonAttribute>();
                HideComponentAttribute hiddenAtt = field.GetCustomAttributeInFrontOrBack<HideComponentAttribute>();
                RequiredAttribute requiredAtt = field.GetCustomAttributeInFrontOrBack<RequiredAttribute>();
                InlineComponentAttribute inlineAtt = field.GetCustomAttributeInFrontOrBack<InlineComponentAttribute>();
                ObjectDomainAttribute domainAtt = field.GetCustomAttributeInFrontOrBack<ObjectDomainAttribute>();

                Type TargetType = field.FieldType;
                ObjectDomains TargetDomain = default;

                PreValidateField(target, field, out bool alreadyFull, out bool isList, ref TargetType);

                GetterAddBehavior addBehavior = requiredAtt != null
                    ? GetterAddBehavior.AutoAdd
                    : GetterAddBehavior.DontAdd;

                if ((getAtt != null || requiredAtt != null || inlineAtt != null) && !alreadyFull)
                {
                    GetterWizard wizard = new()
                    {
                        TargetType = TargetType,
                        TargetDomain = TargetDomain,
                        OverrideAttribute = getAtt,
                        AddBehavior = addBehavior,
                        ContextDomain = ContextDomain,
                    };
                    if (wizard.Valid)
                    {
                         
                    }
                }

                if (hiddenAtt != null)
                {
                    Component val = field.GetValue(target) as Component;
                    if (val != null) val.hideFlags |= HideFlags.HideInInspector;
                }
            }

#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(target);
#endif
        }

        static bool PreValidateField(object target, FieldInfo field, out bool alreadyFull, out bool isList, ref Type trueType)
        {
            if (field.FieldType.IsAssignableFrom(typeof(List<>)))
            {
                isList = true;
                if (field.GetValue(target) is IList literal) alreadyFull = literal.Count > 0;
                else
                {
                    field.SetValue(target, Activator.CreateInstance(field.FieldType));
                    alreadyFull = false;
                }
            }
            else if (field.FieldType.IsAssignableFrom(typeof(SLS.ListUtilities.ListWrapper<>)))
            {
                isList = true;
                if (field.GetValue(target) is IList literal) alreadyFull = literal.Count > 0;
                else
                {
                    field.SetValue(target, Activator.CreateInstance(field.FieldType));
                    alreadyFull = false;
                }
            }
            else if (field.FieldType.IsAssignableTo<IObjectWrapper>())
            {
                isList = false;
                if (field.GetValue(target) is IObjectWrapper literal) alreadyFull = literal.serializedObject;
                else
                {
                    field.SetValue(target, Activator.CreateInstance(field.FieldType));
                    alreadyFull = false;
                }
            }
            else if (field.FieldType.IsAssignableTo<UnityEngine.Object>())
            {
                isList = false;
                alreadyFull = field.GetValue(target) != null;
            }
            else
            {
                alreadyFull = false;
                isList = false;
                return false;
            }
            return true;
        }

        static bool IsSerializedField(FieldInfo field)
        {
            return !field.IsStatic && !field.IsNotSerialized &&
                (field.IsPublic || field.GetCustomAttributeInFrontOrBack<SerializeField>() != null ||
                 field.GetCustomAttributeInFrontOrBack<SerializeReference>() != null);
        }
    }

    public class ComponentDecoratorBase : PropertyAttribute { }

    /// <summary>
    /// Places this field into a custom header on any <see cref="MonoBehaviour"/>
    /// </summary>
    public class HeaderComponentAttribute : ComponentDecoratorBase
    {
        public static void Reset(UnityEngine.Object target) => target.ResetComponents();
    }

    /// <summary>
    /// Adds a GetButton to this propertyDrawer for this Component. When clicked, it will attempt to acquire the component via a default or customized getter wizard. <br/>
    /// Basic Get Button functionality is also provided on <see cref="InlineComponentAttribute"/> and <see cref="HeaderComponentAttribute"/>, add this attribute for customization.
    /// </summary>
    public class GetButtonAttribute : ComponentDecoratorBase
    {
        public GetterOverrides Type;
        public string Data;
        public GetButtonAttribute() { }
        public GetButtonAttribute(GetterOverrides type, string path)
        {
            Type = type;
            Data = path;
        }
        public GetButtonAttribute(string fullOverride)
        {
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
    public class RequiredAttribute : ComponentDecoratorBase
    {
        public static void Reset(UnityEngine.Object target) => target.ResetComponents();
    }

    /// <summary>
    /// Automatically hides the component this field references from the inspector. <br/>
    /// Requires use of <see cref="ComponentDecorators.Reset(MonoBehaviour)"/>
    /// </summary>
    public class HideComponentAttribute : ComponentDecoratorBase
    {
        public HideComponentAttribute(bool allowUnHide = false)
        {
            this.allowUnHide = allowUnHide;
        }

        public bool allowUnHide { get; private set; }

        public static void Reset(UnityEngine.Object target) => target.ResetComponents();
    }

    /// <summary>
    /// Displays the field as a sub-inspector inside of this inspector within a foldout. <br/>
    /// </summary>
    public class InlineComponentAttribute : ComponentDecoratorBase
    {
        public InlineComponentAttribute(bool lockReferenceField = false) => this.lockReferenceField = lockReferenceField;
        public bool lockReferenceField { get; private set; }

        public static void Reset(UnityEngine.Object target) => target.ResetComponents();
    }
}
