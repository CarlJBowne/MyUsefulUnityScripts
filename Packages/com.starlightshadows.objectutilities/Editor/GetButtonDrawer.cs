using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using SLS.EditorUtilities;
using SLS.ListUtilities;
using SLS.ListUtilities.Editor;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace SLS.ObjectUtilities.Editor
{
    [CustomPropertyDrawer(typeof(GetButtonAttribute))]
    public class GetButtonDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            PropertyField main = new(property, preferredLabel);

            main.RegisterDelayedBuildAndPropUpdate(property, () => CreateGetter(property, fieldInfo, main, fieldInfo.GetCustomAttributeInFrontOrBack<GetButtonAttribute>()));

            return main;
            //Debug.Log($"Drawing Get Button for {property.displayName}");
            //PropertyField main = new(property, preferredLabel);
            //return DecoratorGetterUtility.Create(property, fieldInfo, main, (GetButtonAttribute)attribute);
        }

        public static void CreateGetter(SerializedProperty property, FieldInfo fieldInfo, PropertyField main, GetButtonAttribute getAttribute)
        {
            if (main.childCount == 0) return;

            Type fieldType = fieldInfo.FieldType;
            UnityEngine.Object context = property.serializedObject.targetObject;
            ObjectDomainAttribute domainAttribute = fieldInfo.GetCustomAttributeInFrontOrBack<ObjectDomainAttribute>();
            Type targetType = fieldType;
            Type elementType = null;
            bool isCollection = false;
            IList collection = null;
            IObjectWrapper wrapper = null;
            SerializedProperty destination = property;

            if (fieldType.IsAssignableTo<IObjectWrapper>())
            {
                fieldInfo.GetAndActivate(context, property, out wrapper);
                if (wrapper == null) throw new InvalidOperationException($"Unable to initialize wrapper '{fieldType}'.");
                targetType = wrapper.TargetType;
                destination = ObjectWrapperEditorUtilities.FindObjectProperty(property);
            }
            else if (TryGetCollectionElement(fieldType, out elementType))
            {
                isCollection = true;
                collection = fieldInfo.GetValue(context) as IList;
                targetType = elementType;
                if (typeof(IObjectWrapper).IsAssignableFrom(elementType))
                {
                    wrapper = Activator.CreateInstance(elementType) as IObjectWrapper;
                    if (wrapper == null) throw new InvalidOperationException($"Unable to initialize wrapper '{elementType}'.");
                    targetType = wrapper.TargetType;
                }
            }

            ObjectDomain targetDomain = wrapper?.Domain ?? domainAttribute?.domain ?? ObjectDomain.Any;
            GetterWizard wizard = new()
            {
                TargetType = targetType,
                TargetDomain = targetDomain,
                ContextDomain = ObjectDomains.GetContextDomain(context),
                AddBehavior = GetterAddBehavior.AskToAdd,
                OverrideAttribute = getAttribute
            };
            bool supportedType = typeof(UnityEngine.Object).IsAssignableFrom(targetType) || targetType.IsInterface;
            if (!supportedType || !wizard.Valid || (isCollection && collection == null)) return;

            if (main[0] is ObjectField objField)
            {
                if (objField.Q<ButtonElement>() is not ButtonElement exist)
                    objField.Add(new ButtonElement(() =>
                    {
                        if (wizard.Get(property.serializedObject.targetObject, out UnityEngine.Object result))
                            objField.value = result;
                    }, objField));
            }
            else if (main[0] is ListView listView)
            {
                if (listView.Q<ButtonElement>() is not ButtonElement exist)
                    if (listView.Q<Toggle>() is Toggle t)
                        t.Add(new ButtonElement(() =>
                        {
                            if (wizard.Get(property.serializedObject.targetObject, out List<UnityEngine.Object> results))
                                foreach (var item in results)
                                    collection.Add(item);
                            property.serializedObject.ApplyModifiedProperties();
                        })
                        {
                            style = { marginRight = 20f }
                        });
            }
            else if (main[0] is SerializedDictionaryDrawer dictionaryDrawer)
            {
                IDictionary dict = fieldInfo.GetValue(property.serializedObject.targetObject) as IDictionary;
                Type keyType = fieldType.GetGenericArgument(typeof(IDictionary<,>), 1);
                dictionaryDrawer.GetButton.clicked -= dictionaryDrawer.GetButtonFunction;
                dictionaryDrawer.GetButton.Display(true);
                dictionaryDrawer.GetButton.clicked += () =>
                {
                    if (wizard.Get(property.serializedObject.targetObject, out List<UnityEngine.Object> results))
                        dict.Populate(results);
                    property.serializedObject.ApplyModifiedProperties();
                    property.serializedObject.Update();
                    dictionaryDrawer.Populate();
                };
            }
            else if (main[0] is SuperListSerial superList)
            {
                superList.GetButton.clicked -= superList.GetButtonFunction;
                superList.GetButton.Display(true);
                superList.GetButton.clicked += () =>
                {
                    if (wizard.Get(property.serializedObject.targetObject, out List<UnityEngine.Object> results))
                        collection.Populate(results);
                    property.serializedObject.ApplyModifiedProperties();
                    property.serializedObject.Update();
                    superList.Populate();
                };
            }
        }

        static bool TryGetCollectionElement(Type type, out Type elementType)
        {
            for (Type current = type; current != null; current = current.BaseType)
            {
                if (!current.IsGenericType) continue;
                Type definition = current.GetGenericTypeDefinition();
                if (definition == typeof(List<>) || definition == typeof(ListWrapper<>))
                {
                    elementType = current.GetGenericArguments()[0];
                    return true;
                }
            }

            elementType = null;
            return false;
        }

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
                this.Display(!prop.value);
                prop.RegisterValueChangedCallback(ev => { this.Display(ev.newValue == null); });
            }

            void Style()
            {
                text = "G";

                style.width = 16;
                style.height = 19;
                style.marginLeft = 0;
                style.marginRight = 0;
                style.marginTop = 0;
                style.marginBottom = 0;
                style.paddingLeft = 2;
                style.paddingRight = 2;
                style.paddingTop = 0;
                style.paddingBottom = 0;
            }
        }
    }
}
