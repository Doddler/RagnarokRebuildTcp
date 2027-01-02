using System;
using UnityEngine.UIElements;

namespace Assets.Scripts.ImportUtility
{
    [UxmlElement]
    public partial class FilePicker : VisualElement
    {
        public Button Button { get; } = new();
        public Label Label { get; } = new();
        public Label Value { get; } = new();

        public event Action clicked
        {
            add => Button.clicked += value;
            remove => Button.clicked -= value;
        }

        public string label
        {
            get => Label.text;
            set => Label.text = value;
        }

        public string value
        {
            get => Value.text;
            set => Value.text = value;
        }

        public FilePicker()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;

            Button.text = "Button";
            Value.text = "Label";

            row.Add(Button);
            row.Add(Value);

            Add(row);
        }
    }
}