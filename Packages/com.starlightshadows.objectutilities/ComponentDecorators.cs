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
            BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.FlattenHierarchy;
            FieldInfo[] fields = target.GetType().GetFields(flags).Where(f =>
            {
                if (f.GetCustomAttributeInFrontOrBack<SerializeField>() == null) return false;
                GetButtonAttribute getAtt = f.GetCustomAttributeInFrontOrBack<GetButtonAttribute>();
                return GetButtonAttribute.ValidContext(f.FieldType, target.GetType(), getAtt?.methodName != null, getAtt?.location != null);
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

                if (getAtt != null || hiddenAtt != null || requiredAtt != null || inlineAtt != null)
                    field.SetValue(target, GetButtonAttribute.Get(target, field.FieldType, getAtt, addBehavior));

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

        /// <summary>
        /// Places this field into a custom header on any <see cref="MonoBehaviour"/>
        /// </summary>
        /// <param name="require">Whether this parameter is considered required. Purely Editor functionality to warn of missing components</param>
        /// <param name="subLocation">The intended sub-path where the attribute should look for a component, separated by / marks.</param>
        /// <param name="methodName">Optional name of a parameterless method on the target that returns a Component/GameObject/Transform to resolve the component from.</param>
        public GetButtonAttribute(string methodName = null, string subLocation = null)
        {
            this.location = subLocation;
            this.methodName = methodName;
        }

        public static UnityEngine.Object Get(UnityEngine.Object target, Type findType, GetButtonAttribute attribute, AddBehavior addBehavior = AddBehavior.DontAdd)
        {
            if (target == null || findType == null) throw new ArgumentNullException();

            string accessorMethod = attribute?.methodName;
            string subDirectory = attribute?.location;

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
                        return returned as UnityEngine.Object;
                    }
                    return null;
                }
                catch { return null; } // Swallow reflection exceptions and fall back to original behavior
            }

            if (typeof(GlobalAsset<>).IsAssignableFrom(findType))
            {
                PropertyInfo prop = findType.GetProperty("Get", BindingFlags.Public | BindingFlags.Static);
                return prop.GetValue(null) as UnityEngine.Object;
            }

#if UNITY_EDITOR
            if (typeof(ScriptableObject).IsAssignableFrom(findType) && subDirectory == null)
                return ScriptableObject.FindFirstObjectByType(findType);
#endif
            if (typeof(ScriptableObject).IsAssignableFrom(findType) && subDirectory != null) return Resources.Load(subDirectory) as ScriptableObject;

            if (typeof(MonoBehaviour).IsAssignableFrom(target.GetType()))
            {
                if (typeof(Component).IsAssignableFrom(findType))
                {
                    if (subDirectory != null)
                    {
                        MonoBehaviour mTarget = target as MonoBehaviour;
                        string[] directory = subDirectory.Split('/');
                        GameObject foundSubTarget = mTarget.gameObject;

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
                        if (foundSubTarget == null) foundSubTarget = mTarget.gameObject;
                        return GetOnGameObject(foundSubTarget);


                        
                    }
                    return GetOnGameObject((target as MonoBehaviour).gameObject);
                    Component GetOnGameObject(GameObject go = null)
                    {
                        if (!typeof(MonoBehaviour).IsAssignableFrom(target.GetType())) return null;
                        if (go == null) go = (target as MonoBehaviour).gameObject;
                        Component comp = go.GetComponent(findType);
                        if (comp != null) return comp;
                        if (addBehavior != AddBehavior.DontAdd)
                        {
#if UNITY_EDITOR
                            if (Application.isPlaying) comp = go.AddComponent(findType);
                            else if (addBehavior == AddBehavior.AutoAdd || EditorUtility.DisplayDialog("Component Not Found", $"The component of type '{findType.Name}' was not found on GameObject '{go.name}'. Would you like to add it?", "Yes", "No"))
                            {
                                comp = go.AddComponent(findType);
                                Undo.RegisterCreatedObjectUndo(comp, "Add Related Component");
                            }
#else
                    comp = go.AddComponent(componentType);
#endif
                        }
                        return comp;
                    }
                }
                if (findType == typeof(GameObject) && subDirectory != null)
                {
                    MonoBehaviour mTarget = target as MonoBehaviour;
                    string[] directory = subDirectory.Split('/');
                    GameObject foundSubTarget = mTarget.gameObject;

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
                    return foundSubTarget;
                }
            }

            return null;
        }

        public static bool ValidContext(Type findType, Type contextType, bool getter, bool location)
        {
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
