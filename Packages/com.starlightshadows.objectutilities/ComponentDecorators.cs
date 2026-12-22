using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;
using System.Linq;
using SLS.Singletons;
using Unity.VisualScripting;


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
            BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.FlattenHierarchy;
            FieldInfo[] fields = target.GetType().GetFields(flags).Where(f =>
            {
                if (!IsSerializedField(f)) return false;
                GetButtonAttribute getAtt = f.GetCustomAttributeInFrontOrBack<GetButtonAttribute>();
                bool decorated = getAtt != null ||
                    f.GetCustomAttributeInFrontOrBack<HideComponentAttribute>() != null ||
                    f.GetCustomAttributeInFrontOrBack<RequiredAttribute>() != null ||
                    f.GetCustomAttributeInFrontOrBack<InlineComponentAttribute>() != null ||
                    f.GetCustomAttributeInFrontOrBack<HeaderComponentAttribute>() != null;
                return decorated && GetButtonAttribute.ValidContext(f.FieldType, target.GetType(), getAtt?.methodName != null, getAtt?.location != null);
            }).ToArray();

            foreach (FieldInfo field in fields)
            {
                GetButtonAttribute getAtt = field.GetCustomAttributeInFrontOrBack<GetButtonAttribute>();
                HideComponentAttribute hiddenAtt = field.GetCustomAttributeInFrontOrBack<HideComponentAttribute>();
                RequiredAttribute requiredAtt = field.GetCustomAttributeInFrontOrBack<RequiredAttribute>();
                InlineComponentAttribute inlineAtt = field.GetCustomAttributeInFrontOrBack<InlineComponentAttribute>();

                GetButtonAttribute.AddBehavior addBehavior = requiredAtt != null
                    ? GetButtonAttribute.AddBehavior.AutoAdd
                    : GetButtonAttribute.AddBehavior.DontAdd;

                object fieldValue = field.GetValue(target);
                if (fieldValue == null && typeof(IObjectWrapper).IsAssignableFrom(field.FieldType))
                {
                    fieldValue = Activator.CreateInstance(field.FieldType);
                    field.SetValue(target, fieldValue);
                }

                if (fieldValue is IObjectWrapper wrapper)
                {
                    GetButtonAttribute.Get(target, wrapper, getAtt, addBehavior);
                }
                else
                {
                    field.SetValue(target, GetButtonAttribute.Get(target, field.FieldType, getAtt, addBehavior));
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

        static bool IsSerializedField(FieldInfo field)
        {
            return !field.IsStatic && !field.IsNotSerialized &&
                (field.IsPublic || field.GetCustomAttributeInFrontOrBack<SerializeField>() != null ||
                 field.GetCustomAttributeInFrontOrBack<SerializeReference>() != null);
        }
    }

    /// <summary>
    /// Adds a GetButton to this propertyDrawer for this Component. When clicked, it will attempt to find the component on the same GameObject or in a sub-location and assign it to this field. <br/>
    /// Basic Get Button functionality is also provided on <see cref="InlineComponentAttribute"/> and <see cref="HeaderComponentAttribute"/>, add this attribute for customization.
    /// </summary>
    public class GetButtonAttribute : PropertyAttribute
    {
        /// <summary>
        /// An optional sub-location path where the attribute should look for a component, separated by / marks. <br/>
        /// </summary>
        public string location;
        /// <summary>
        /// Optional name of an instance method (on the target MonoBehaviour) to call via reflection to obtain the component.
        /// The method must intake a bool to indicate whether to add the component if not found, and return the component if found or added. <br/>
        /// Use as a named argument: [GetButton(methodName: nameof(GetTarget))] <br/>
        /// Overrides subLocation.
        /// </summary>
        public string methodName;
        public GetterWizard Wizard { get; private set; }

        /// <summary>
        /// Places this field into a custom header on any <see cref="MonoBehaviour"/>
        /// </summary>
        /// <param name="require">Whether this parameter is considered required. Purely Editor functionality to warn of missing components</param>
        /// <param name="subLocation">The intended sub-path where the attribute should look for a component, separated by / marks.</param>
        /// <param name="methodName">Optional name of a parameterless method on the target that returns a Component/GameObject/Transform to resolve the component from.</param>
        public GetButtonAttribute(string methodName = null, string subLocation = null)
        {
            this.methodName = methodName;
            location = subLocation;
        }

        public GetButtonAttribute(GetterWizard wizard)
        {
            Wizard = wizard ?? throw new ArgumentNullException(nameof(wizard));
        }

        public GetButtonAttribute(Type targetType, ObjectDomains domain, GetterOverrides overrideType, string overrideString)
        {
            Wizard = new GetterWizard(targetType).DomainContext(domain).Override(overrideType, overrideString);
        }

        GetterWizard GetWizard(Type targetType, ObjectDomains domain, AddBehavior addBehavior)
        {
            if (Wizard == null)
                Wizard = new GetterWizard(targetType).DomainContext(domain);
            else if (Wizard.TargetType == null)
                Wizard.TargetType = targetType;

            if (!Wizard.HasOverride)
            {
                if (!string.IsNullOrEmpty(methodName))
                    Wizard.Override(GetterOverrides.Method, methodName);
                else if (!string.IsNullOrEmpty(location))
                {
                    bool componentTarget = typeof(Component).IsAssignableFrom(targetType) || targetType.IsInterface;
                    GetterOverrides locationOverride = domain == ObjectDomains.Instance ||
                        (domain == ObjectDomains.Any && componentTarget)
                        ? GetterOverrides.Child
                        : GetterOverrides.Resource;
                    Wizard.Override(locationOverride, location);
                }
            }
            Wizard.AddBehavior = addBehavior;
            if (!string.IsNullOrEmpty(methodName))
                Wizard.MethodArguments = new object[] { addBehavior != AddBehavior.DontAdd };
            return Wizard;
        }

        static ObjectDomains GetDefaultDomain(Type findType)
        {
            if (typeof(Component).IsAssignableFrom(findType) || findType == typeof(GameObject)) return ObjectDomains.Instance;
            if (typeof(ScriptableObject).IsAssignableFrom(findType)) return ObjectDomains.ScriptableObject;
            return ObjectDomains.Any;
        }

        public static bool Get(UnityEngine.Object target, IObjectWrapper wrapper, GetButtonAttribute attribute, AddBehavior addBehavior = AddBehavior.DontAdd)
        {
            if (target == null) throw new ArgumentNullException(nameof(target));
            if (wrapper == null) throw new ArgumentNullException(nameof(wrapper));

            GetterWizard wizard = attribute?.GetWizard(wrapper.TargetType, wrapper.Domain, addBehavior) ??
                new GetterWizard(wrapper) { AddBehavior = addBehavior };
            if (target is Component component)
                return wizard.Get(wrapper, component, out UnityEngine.Object _);
            if (target is ScriptableObject asset)
            {
                wizard.AssetContext();
                return wizard.Get(wrapper, asset, out UnityEngine.Object _);
            }
            return false;
        }

        public static UnityEngine.Object Get(UnityEngine.Object target, Type findType, GetButtonAttribute attribute, AddBehavior addBehavior = AddBehavior.DontAdd)
        {
            if (target == null) throw new ArgumentNullException(nameof(target));
            if (findType == null) throw new ArgumentNullException(nameof(findType));

            ObjectDomains domain = GetDefaultDomain(findType);
            GetterWizard wizard = attribute?.GetWizard(findType, domain, addBehavior) ??
                new GetterWizard(findType) { AddBehavior = addBehavior };
            if (target is Component component)
                return wizard.Get(component, out UnityEngine.Object result) ? result : null;
            if (target is ScriptableObject asset)
            {
                wizard.AssetContext();
                return wizard.Get(asset, out UnityEngine.Object result) ? result : null;
            }
            return null;
        }

        public static bool ValidContext(Type findType, Type contextType, bool getter, bool location)
        {
            if (typeof(IObjectWrapper).IsAssignableFrom(findType)) return true;
            if (!typeof(UnityEngine.Object).IsAssignableFrom(findType)) return false;

            if (getter) return true;

            if (typeof(GlobalAsset<>).IsAssignableFrom(findType)) return true;

#if UNITY_EDITOR
            if (typeof(ScriptableObject).IsAssignableFrom(findType) && !location) return true;
#endif
            if (typeof(ScriptableObject).IsAssignableFrom(findType) && location) return true;

            if (typeof(MonoBehaviour).IsAssignableFrom(contextType))
            {
                if (typeof(Component).IsAssignableFrom(findType)) return true;
                if (findType == typeof(GameObject) && location) return true;
                if (typeof(ScriptableObject).IsAssignableFrom(findType) && location) return true;
            }

            return false;
        }

        public static void Reset(UnityEngine.Object target) => target.ResetComponents();

        public enum AddBehavior
        {
            DontAdd,
            AskToAdd,
            AutoAdd
        }

#if UNITY_EDITOR
        public class ButtonElement : Button
        {
            public ButtonElement(Action clickAction) : base(clickAction) => Style();
            public ButtonElement(Action clickAction, PropertyField prop) : base(clickAction)
            {
                Style();
                prop.RegisterValueChangeCallback(ev => { this.Display(ev.changedProperty.objectReferenceValue == null); });
            }
            public ButtonElement(Action clickAction, ObjectField prop) : base(clickAction)
            {
                Style();
                prop.RegisterValueChangedCallback(ev => { this.Display(ev.newValue == null); });
            }

            void Style()
            {
                text = "G";

                style.width = 16;
                style.height = 19;
                style.marginLeft = 0;
                style.marginRight = 0;
                style.marginTop = 1;
                style.marginBottom = 0;
                style.paddingLeft = 2;
                style.paddingRight = 2;
                style.paddingTop = 0;
                style.paddingBottom = 0;
            }
        }
#endif
    }

    /// <summary>
    /// Places this field into a custom header on any <see cref="MonoBehaviour"/>
    /// </summary>
    public class HeaderComponentAttribute : PropertyAttribute
    {
        public static void Reset(UnityEngine.Object target) => target.ResetComponents();
    }

    /// <summary>
    /// Marks this Component as required for Component Headers and Get Buttons.
    /// </summary>
    public class RequiredAttribute : PropertyAttribute
    {
        public static void Reset(UnityEngine.Object target) => target.ResetComponents();
    }

    /// <summary>
    /// Automatically hides the component this field references from the inspector. <br/>
    /// Requires use of <see cref="ComponentDecorators.Reset(MonoBehaviour)"/>
    /// </summary>
    public class HideComponentAttribute : PropertyAttribute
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
    public class InlineComponentAttribute : PropertyAttribute
    {
        public InlineComponentAttribute(bool lockReferenceField = false) => this.lockReferenceField = lockReferenceField;
        public bool lockReferenceField { get; private set; }

        public static void Reset(UnityEngine.Object target) => target.ResetComponents();
    }
}
