using System;
using System.Collections.Generic;
using System.Text;
using SLS.EditorUtilities;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;
/*
namespace SLS.EditorUtilities
{
    public class InlineObjectField : Foldout
    {
        public readonly VisualElement headerContainer;
        public readonly Label headerLabel;
        public readonly Toggle arrowIcon;

        public ObjectField referenceField { get; private set; }
        public InspectorElement inspectorElement { get; private set; }

        public InlineObjectField(ObjectField referenceField) : base()
        {
            this.referenceField = referenceField;
            this.binding = this.referenceField.binding;
            this.SetupHeader(out headerContainer, out arrowIcon);
            headerLabel = arrowIcon.labelElement;

            headerLabel.text = referenceField.label;
            referenceField.label = "";

            headerContainer.Add(this.referenceField);

            this.referenceField.RegisterValueChangedCallback(ev =>
            {
                inspectorElement = new(ev.newValue);
                Clear();
                Add(inspectorElement);
            });
        }
        public void RegisterValueChangeCallback(EventCallback<ChangeEvent<UnityEngine.Object>> callback) => referenceField.UnregisterValueChangedCallback(callback);
    }
}*/