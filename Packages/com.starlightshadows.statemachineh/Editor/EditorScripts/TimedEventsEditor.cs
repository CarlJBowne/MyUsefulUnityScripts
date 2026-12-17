using System;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using SLS.EditorUtilities;
using SLS.ListUtilities.Editor;
using SLS.StateMachineUltimate.Editor;
using SLS.StateMachineUltimate.Timelines;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using static SLS.ListUtilities.Editor.SerializedDictionaryPropDrawer;
using static SLS.StateMachineUltimate.Timelines.TimedEvents;

namespace SLS.StateMachineUltimate.Timelines.Editor
{
    [CustomEditor(typeof(TimedEvents))]
    public class TimedEventsEditor : UnityEditor.Editor
    {
        SerializedProperty eventsListProperty;
        Label emptyLabel;
        VisualElement root;
        ListDrawer list;

        private string noEventsHelpBoxText = "No timed events have been added. This system will not work without at least one. Click the + button to add one.";

        public override VisualElement CreateInspectorGUI()
        {
            root = new();

            serializedObject.Update();
            eventsListProperty = serializedObject.FindProperty(nameof(TimedEvents.events));
            list = new ListDrawer(eventsListProperty).AddTo(root);
            list.PostBuildAction += () => emptyLabel.visible = list.visCount == 0;

            emptyLabel = new Label(noEventsHelpBoxText)
            {
                style =
                    {
                        unityTextAlign = TextAnchor.MiddleLeft,
                        paddingLeft = 2,
                        paddingTop = 2,
                        paddingBottom = 2,
                    }
            }.AddTo(root);
            list.PostBuildAction();

            SerializedProperty currentLoopValue = serializedObject.FindProperty(nameof(TimedEvents.loopAfterLastEvent));
            Button loopButton = null;
            loopButton = new Button(UpdateLoop)
            {
                text = "Loop",
                style =
                    {
                        backgroundColor = currentLoopValue.boolValue ? Color.gray5 : Color.gray2,
                        color = currentLoopValue.boolValue ? Color.white : Color.gray4,
                        width = 80,
                        height = 18,
                    }
            }.AddTo(root);
            void UpdateLoop()
            {
                currentLoopValue.boolValue = !currentLoopValue.boolValue;
                loopButton.style.backgroundColor = currentLoopValue.boolValue ? Color.gray5 : Color.gray2;
                loopButton.style.color = currentLoopValue.boolValue ? Color.white : Color.gray4;
                serializedObject.ApplyModifiedProperties();
            }


            return root;
        }



        internal class ListDrawer : SuperListSerial
        {
            public ListDrawer(SerializedProperty listProperty) : base("Timed Events")
            {
                BindHeader(listProperty);
                Serialize(listProperty, null);
                Populate();
                EstablishGetButton();
            }

            public override SuperList.ListItem ItemFactory() => new ItemDrawer();

            public override bool allowReorder => false;

            public override void ValueFactory(int index, int source = -1)
            {
                ValueFactoryOnProperty(property, index, source);
                if (index > 0)
                    property.GetArrayElementAtIndex(index).FindPropertyRelative("time").floatValue =
                        property.GetArrayElementAtIndex(index - 1).FindPropertyRelative("time").floatValue + .001f;
                property.serializedObject.ApplyModifiedProperties();
            }

            public void ReorderElements(int index, ChangeEvent<float> ev)
            {
                if (ev.previousValue == ev.newValue) return;
                int dest = index;
                if (ev.previousValue < ev.newValue)
                {
                    if (index == items.Count - 1) return;
                    for (; dest < items.Count - 1; dest++)
                    {
                        if (ev.newValue < ((ItemDrawer)items[index + 1]).TimeProp.floatValue) break;
                    }
                    if (dest == index) return;
                }
                else
                {
                    if (ev.newValue < 0)
                    {
                        ((ItemDrawer)items[index]).TimeProp.floatValue = 0;
                        ((ItemDrawer)items[index]).TimeField.SetValueWithoutNotify(0);
                    }
                    if (index == 0) return;
                    for (; dest > 0; dest--)
                    {
                        if (ev.newValue > ((ItemDrawer)items[index - 1]).TimeProp.floatValue) break;
                    }
                }

                if (dest != index)
                    ValueReorder(index, dest);

                Populate();
            }

            public override SLS.ListUtilities.Editor.SuperList Populate()
            {
                base.Populate();
                PostBuildAction?.Invoke();
                return this;
            }

            public Action PostBuildAction;

        }
        internal class ItemDrawer : SuperListSerial.ListItem
        {
            public new ListDrawer parent => (ListDrawer)base.parent;

            public SerializedProperty TimeProp { get; private set; }
            public FloatField TimeField { get; private set; }
            public SerializedProperty EventProp { get; private set; }
            public PropertyField EventField { get; private set; }

            protected override void Serialize(bool reserialize = false)
            {
                property = propertyGetter;
                TimeProp = property.FindPropertyRelative("time");
                EventProp = property.FindPropertyRelative("output");
                AssertProperties(property, TimeProp, EventProp);

                if (!reserialize) return;
                TimeField?.Unbind();
                EventField?.Unbind();
                TimeField?.BindProperty(TimeProp);
                EventField?.BindProperty(EventProp);
            }

            protected override VisualElement BuildContent()
            {
                TimeProp = property.FindPropertyRelative("time");
                EventProp = property.FindPropertyRelative("output");

                content = new VisualElement()
                {
                    style =
                    {
                        flexDirection = FlexDirection.Row
                    }
                };

                TimeField = new FloatField().AddTo(content, t =>
                {
                    t.label = "T:";
                    t.labelElement.style.flexGrow = 0;
                    t.labelElement.style.flexShrink = 1f;
                    t.labelElement.style.minWidth = 0;
                    t.style.maxHeight = EditorGUIUtility.singleLineHeight;
                    t.style.minWidth = 90;
                    t.style.maxWidth = 90;
                    t.isDelayed = true;
                    t.BindProperty(TimeProp);
                    RegisterContextMenu(t);
                    t.DelayedBuild(() => t.RegisterValueChangedCallback(ev => parent.ReorderElements(Index, ev)));
                });

                EventField = new PropertyField().AddTo(content, e =>
                {
                    e.BindProperty(EventProp);
                    e.style.flexGrow = 1f;
                });

                return content;
            }
        }
    }
}
