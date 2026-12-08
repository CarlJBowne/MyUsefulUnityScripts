using System;
using System.Collections.Generic;
using System.Text;
using SLS.EditorUtilities;
using UnityEngine;
using UnityEngine.UIElements;

namespace SLS.ListUtilities.Editor
{
    public enum SelectionOp
    {
        Normal,
        ForceSingle,
        Shift,
        Control,
    }
    public class EnterDataMenu : VisualElement
    {
        public EnterDataMenu(Action<string> result, bool Override = false)
        {
            if (Override) return;
            style.flexDirection = FlexDirection.Row;
            this.Display(false);

            TextField = new TextField("").AddTo(this);
            TextField.style.flexGrow = 1f;

            Result = result;
            FinishButton = new Button(Complete).AddTo(this);
            FinishButton.style.width = 20;
            FinishButton.text = "+";
            FinishButton.style.backgroundColor = new Color(.5f, .75f, .5f);
        }

        public TextField TextField { get; protected set; }
        public Button FinishButton { get; protected set; }
        public Action<string> Result { get; protected set; }

        public virtual void Show()
        {
            if (!parent.IsDisplay()) parent.Display(true);
            this.Display(!this.IsDisplay());
            TextField.Focus();
        }
        protected virtual void Complete()
        {
            Result?.Invoke(TextField.text);
            TextField.SetValueWithoutNotify("");
            this.Display(false);
        }
    }
}
