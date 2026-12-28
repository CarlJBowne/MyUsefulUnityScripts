using System;
using System.Collections.Generic;
using System.Reflection;
using SLS.EditorUtilities;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace SLS.ObjectUtilities.Editor
{
    [CustomPropertyDrawer(typeof(InlineComponentAttribute))]
    public class InlineComponentDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            PropertyField main = new(property, preferredLabel);
            if (!(fieldInfo.FieldType.Is<Component>() || fieldInfo.FieldType.Is<IObjectWrapper>())) return main;
            if (fieldInfo.GetCustomAttributeInFrontOrBack<GetButtonAttribute>() == null) 
                main.RegisterDelayedBuildAndPropUpdate(property, () => GetButtonDrawer.CreateGetter(property, fieldInfo, main, null));
            string stateID = $"{property.serializedObject.targetObject.GetType()}_{property.propertyPath}";
            Foldout foldout = new()
            {
                text = property.displayName,
                value = SessionState.GetBool(stateID, false)
            };
            foldout.RegisterValueChangedCallback(change => SessionState.SetBool(stateID, change.newValue));
            foldout.Add(main);
            foldout.DelayedBuild((f, relations) =>
            {
                relations.label.Display(false);
                relations.toggle.Add(main);
                main.style.marginLeft = 0;
            });
            main.RegisterDelayedBuildAndPropUpdate(property, () =>
            {
                main.style.flexGrow = 1f;
                ObjectField objectField = main.Q<ObjectField>();
                if (objectField == null) return;

                VisualElement inspector = null;
                void ShowInspector(UnityEngine.Object target)
                {
                    inspector?.RemoveFromHierarchy();
                    if (target == property.serializedObject.targetObject) return;
                    inspector = target == null ? null : new InspectorElement(target);
                    if (inspector != null) foldout.Add(inspector);
                }

                objectField.RegisterValueChangedCallback(change => ShowInspector(change.newValue));
                if (objectField.value != null) ShowInspector(objectField.value);
            });
            return foldout;
        }
    }

    [CustomPropertyDrawer(typeof(HideComponentAttribute))]
    public class HideComponentDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            PropertyField main = new(property, preferredLabel);
            if (!(fieldInfo.FieldType.Is<Component>() || fieldInfo.FieldType.Is<IObjectWrapper>())) return main;
            HideComponentAttribute hideAttribute = (HideComponentAttribute)attribute;
            UnityEngine.Object context = property.serializedObject.targetObject;
            string stateID = $"{context.GetType()}_{property.propertyPath}";

            main.RegisterCallbackOnce<AttachToPanelEvent>(_ => main.schedule.Execute(() =>
            {
                ObjectField objectField = main.Q<ObjectField>();
                if (objectField == null) return;

                ApplyHide(objectField.value);
                objectField.RegisterValueChangedCallback(change =>
                {
                    if (change.previousValue is Component previous && previous.hideFlags.HasFlag(HideFlags.HideInInspector))
                    {
                        previous.hideFlags &= ~HideFlags.HideInInspector;
                        EditorUtility.SetDirty(previous);
                    }
                    ApplyHide(change.newValue);
                });

                if (hideAttribute.allowUnHide)
                    objectField.AddManipulator(new ContextualMenuManipulator(menuEvent =>
                    {
                        menuEvent.menu.AppendAction("Toggle Hide", _ =>
                        {
                            UnityEngine.Object referenced = GetObjectReference(property);
                            if (referenced == null) return;
                            referenced.hideFlags ^= HideFlags.HideInInspector;
                            SessionState.SetBool(stateID, !referenced.hideFlags.HasFlag(HideFlags.HideInInspector));
                            EditorUtility.SetDirty(referenced);
                        });
                    }));
            }));

            return main;

            void ApplyHide(UnityEngine.Object referenced)
            {
                if (referenced is not Component component) return;
                bool shouldHide = !hideAttribute.allowUnHide || !SessionState.GetBool(stateID, false);
                if (shouldHide) component.hideFlags |= HideFlags.HideInInspector;
                else component.hideFlags &= ~HideFlags.HideInInspector;
                EditorUtility.SetDirty(component);
            }
        }

        static UnityEngine.Object GetObjectReference(SerializedProperty property)
        {
            if (property.propertyType == SerializedPropertyType.ObjectReference) return property.objectReferenceValue;
            SerializedProperty wrappedObject = ObjectWrapperEditorUtilities.FindObjectProperty(property);
            return wrappedObject.objectReferenceValue;
        }
    }
}
