using System;
using System.Collections.Generic;
using System.Text;
using SLS.ListUtilities.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

public class ListTestEditor : EditorWindow
{
    [MenuItem("Examples/List Test Window")]
    public static void ShowExample()
    {
        ListTestEditor wnd = GetWindow<ListTestEditor>();
        wnd.titleContent = new GUIContent("MyEditorWindow");
    }

    public void CreateGUI()
    {
        SuperListDirect list = new("Test List")
        {
            itemFactory = () => new SuperListDirect.ListItem(i => new TextField(), i => { }),
            CountSource = () => 0
        };
        list.Populate();
        rootVisualElement.Add(list);
    }

    
}