using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;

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
        /// <see cref="GetButtonAttribute"/>
        /// <see cref="HeaderComponentAttribute"/>
        /// <see cref="RequiredAttribute"/>
        /// <see cref="InlineComponentAttribute"/>
        /// </summary>
        /// <param name="target"></param>
        public static void ResetComponents(this MonoBehaviour target)
        {
            //Run through all fields with HeaderItemAttribute or PlaceInHeaderAttribute
            FieldInfo[] fields = target.GetType().GetFields();
            foreach (FieldInfo field in fields)
            {
                GetButtonAttribute getAtt = field.GetCustomAttribute<GetButtonAttribute>();
                HideComponentAttribute hiddenAtt = field.GetCustomAttribute<HideComponentAttribute>();
                RequiredAttribute requiredAtt = field.GetCustomAttribute<RequiredAttribute>();
                InlineComponentAttribute inlineAtt = field.GetCustomAttribute<InlineComponentAttribute>();

                GetButtonAttribute.AddBehavior addBehavior = requiredAtt != null
                    ? GetButtonAttribute.AddBehavior.AutoAdd
                    : GetButtonAttribute.AddBehavior.DontAdd;

                if (getAtt != null || hiddenAtt != null || requiredAtt != null || inlineAtt != null)
                    field.SetValue(target, GetButtonAttribute.Get(target, field.FieldType, getAtt, addBehavior));

                if (hiddenAtt != null)
                {
                    Component val = field.GetValue(target) as Component;
                    if (val != null) val.hideFlags |= HideFlags.HideInInspector;
                }
            }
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
        public string subLocation;
        /// <summary>
        /// Optional name of an instance method (on the target MonoBehaviour) to call via reflection to obtain the component.
        /// The method must intake a bool to indicate whether to add the component if not found, and return the component if found or added. <br/>
        /// Use as a named argument: [GetButton(methodName: nameof(GetTarget))] <br/>
        /// Overrides subLocation.
        /// </summary>
        public string methodName;

        /// <summary>
        /// Places this field into a custom header on any <see cref="MonoBehaviour"/>
        /// </summary>
        /// <param name="require">Whether this parameter is considered required. Purely Editor functionality to warn of missing components</param>
        /// <param name="subLocation">The intended sub-path where the attribute should look for a component, separated by / marks.</param>
        /// <param name="methodName">Optional name of a parameterless method on the target that returns a Component/GameObject/Transform to resolve the component from.</param>
        public GetButtonAttribute(string methodName = null, string subLocation = null)
        {
            this.subLocation = subLocation;
            this.methodName = methodName;
        }

        public static Component Get(MonoBehaviour target, Type componentType, GetButtonAttribute attribute, AddBehavior addBehavior = AddBehavior.DontAdd)
        {
            if (target == null || componentType == null) throw new ArgumentNullException();

            string accessorMethod = attribute?.methodName;
            string subDirectory = attribute?.subLocation;

            if (accessorMethod == null || subDirectory == null)
            {
                if (accessorMethod != null)
                {
                    try
                    {
                        BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.FlattenHierarchy;
                        MethodInfo method = target.GetType().GetMethod(accessorMethod, flags);
                        if (method != null && method.GetParameters().Length == 1)
                        {
                            object[] parameters = new object[] { addBehavior != AddBehavior.DontAdd };
                            var returned = method.Invoke(target, parameters);
                            return returned as Component;
                        }
                    }
                    catch { } // Swallow reflection exceptions and fall back to original behavior
                }
                else if (subDirectory != null)
                {
                    string[] directory = subDirectory.Split('/');
                    GameObject foundSubTarget = target.gameObject;

                    foreach (var d in directory)
                    {
                        Transform child = foundSubTarget.transform.Find(d);
                        if (child != null) foundSubTarget = child.gameObject;
                        else
                        {
                            foundSubTarget = null;
                            break;
                        }
                    }
                    if (foundSubTarget == null) foundSubTarget = target.gameObject;
                    return GetOnGameObject(foundSubTarget);
                }
            }
            return GetOnGameObject();

            Component GetOnGameObject(GameObject go = null)
            {
                if (go == null) go = target.gameObject;
                Component comp = go.GetComponent(componentType);
                if (comp != null) return comp;
                if (addBehavior != AddBehavior.DontAdd)
                {
#if UNITY_EDITOR
                    if (Application.isPlaying) comp = go.AddComponent(componentType);
                    else if (addBehavior == AddBehavior.AutoAdd || EditorUtility.DisplayDialog("Component Not Found", $"The component of type '{componentType.Name}' was not found on GameObject '{go.name}'. Would you like to add it?", "Yes", "No"))
                    {
                        comp = go.AddComponent(componentType);
                        Undo.RegisterCreatedObjectUndo(comp, "Add Related Component");
                    }
#else
                    comp = go.AddComponent(componentType);
#endif
                }
                return comp;
            }
        }


        public static void Reset(MonoBehaviour target) => target.ResetComponents();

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
        public static void Reset(MonoBehaviour target) => target.ResetComponents();
    }

    public class RequiredAttribute : PropertyAttribute
    {
        public static void Reset(MonoBehaviour target) => target.ResetComponents();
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

        public static void Reset(MonoBehaviour target) => target.ResetComponents();
    }

    /// <summary>
    /// Displays the field as a sub-inspector inside of this inspector within a foldout. <br/>
    /// </summary>
    public class InlineComponentAttribute : PropertyAttribute
    {
        public InlineComponentAttribute(bool lockReferenceField = false) => this.lockReferenceField = lockReferenceField;
        public bool lockReferenceField { get; private set; }

        public static void Reset(MonoBehaviour target) => target.ResetComponents();
    }
}
