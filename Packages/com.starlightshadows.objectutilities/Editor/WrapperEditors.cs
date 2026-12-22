using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace SLS.ObjectUtilities.Editor
{
    public class WrappedObjectField : ObjectField
    {
        readonly SerializedProperty objectProperty;
        readonly Type targetType;
        readonly ObjectDomains domain;
        ObjectPickerMenu pickerMenu;

        public WrappedObjectField(SerializedProperty wrapperProperty, IObjectWrapper wrapper, string label = null)
            : this(ObjectWrapperEditorUtilities.FindObjectProperty(wrapperProperty),
                wrapper == null ? throw new ArgumentNullException(nameof(wrapper)) : wrapper.TargetType,
                wrapper.Domain, label) { }

        public WrappedObjectField(SerializedProperty objectProperty, Type targetType,
            ObjectDomains domain, string label = null)
            : base(label ?? (targetType == null ? null : targetType.Name))
        {
            this.objectProperty = objectProperty ?? throw new ArgumentNullException(nameof(objectProperty));
            this.targetType = IObjectWrapper.ValidateTargetType(targetType);
            this.domain = ObjectDomain.ValidateDomain(domain);
            allowSceneObjects = domain is ObjectDomains.Any or ObjectDomains.Instance;
            objectType = typeof(UnityEngine.Object);

            SetValueWithoutNotify(objectProperty.objectReferenceValue);
            RegisterCallback<ChangeEvent<UnityEngine.Object>>(OnFieldValueChanged);
            RegisterCallback<DragUpdatedEvent>(OnDragUpdated, TrickleDown.TrickleDown);
            RegisterCallback<DragPerformEvent>(OnDragPerform, TrickleDown.TrickleDown);
            pickerMenu = new ObjectPickerMenu(targetType, domain, onSelected: value => { SetValue(value); });

            VisualElement selector = this.Q<VisualElement>(classes: "unity-object-field__selector");
            if (selector != null)
            {
                selector.RegisterCallback<MouseDownEvent>(evt =>
                {
                    if (evt.button != 0) return;
                    evt.StopImmediatePropagation();
                    pickerMenu.Show(worldBound);
                }, TrickleDown.TrickleDown);
            }

            VisualElement display = this.Q<VisualElement>(classes: "unity-object-field-display");
            if (display != null)
            {
                display.Add(new Label(targetType.Name)
                {
                    style =
                    {
                        paddingTop = 1,
                        paddingLeft = 0,
                        paddingRight = 0,
                        unityFontStyleAndWeight = FontStyle.Italic
                    }
                });
            }
        }

        void OnDragUpdated(DragUpdatedEvent evt)
        {
            if (CanAcceptDrag()) return;
            DragAndDrop.visualMode = DragAndDropVisualMode.Rejected;
            evt.StopImmediatePropagation();
        }

        void OnDragPerform(DragPerformEvent evt)
        {
            if (CanAcceptDrag()) return;
            DragAndDrop.visualMode = DragAndDropVisualMode.Rejected;
            evt.StopImmediatePropagation();
        }

        bool CanAcceptDrag()
        {
            UnityEngine.Object[] draggedObjects = DragAndDrop.objectReferences;
            return draggedObjects.Length == 1 && draggedObjects[0] != null &&
                   IObjectWrapper.TryGetTarget(domain, targetType, draggedObjects[0], out _);
        }

        void OnFieldValueChanged(ChangeEvent<UnityEngine.Object> evt)
        {
            if (!SetValue(evt.newValue))
            {
                SetValueWithoutNotify(evt.previousValue);
                evt.StopImmediatePropagation();
            }
        }

        bool SetValue(UnityEngine.Object value)
        {
            UnityEngine.Object target = null;
            if (value != null && !IObjectWrapper.TryGetTarget(domain, targetType, value, out target)) return false;

            objectProperty.objectReferenceValue = target;
            objectProperty.serializedObject.ApplyModifiedProperties();
            SetValueWithoutNotify(target);
            return true;
        }
    }

    [CustomPropertyDrawer(typeof(IObjectWrapper), true)]
    public class ObjectWrapperEditor : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            IObjectWrapper wrapper = GetWrapperValue(property) as IObjectWrapper;
            if (wrapper == null)
                throw new InvalidOperationException($"Unable to read the wrapper value at '{property.propertyPath}'.");
            return new WrappedObjectField(property, wrapper, property.displayName);
        }

        static object GetWrapperValue(SerializedProperty property)
        {
            object value = property.serializedObject.targetObject;
            foreach (string part in property.propertyPath.Split('.'))
            {
                if (part == "Array") continue;
                if (part.StartsWith("data[", StringComparison.Ordinal))
                {
                    int index = int.Parse(part.Substring(5, part.Length - 6));
                    value = ((System.Collections.IList)value)[index];
                    continue;
                }

                FieldInfo field = null;
                for (Type type = value.GetType(); type != null && field == null; type = type.BaseType)
                    field = type.GetField(part, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (field == null)
                    throw new InvalidOperationException($"Unable to find field '{part}' while reading '{property.propertyPath}'.");
                value = field.GetValue(value);
            }
            return value;
        }
    }

    [CustomPropertyDrawer(typeof(ObjectDomainAttribute))]
    public class DomainAttributeEditor : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            ObjectDomainAttribute domainAttribute = (ObjectDomainAttribute)attribute;
            return new WrappedObjectField(property, fieldInfo.FieldType, domainAttribute.domain, property.displayName);
        }
    }

    public class ObjectPickerMenu : VisualElement
    {
        public void Show(Rect worldBound) => UnityEditor.PopupWindow.Show(worldBound, new ObjectPickerPopup(this));

        readonly Type targetType;
        readonly List<ObjectDomains> validDomains = new();
        readonly bool multiSelect;
        readonly Action<UnityEngine.Object> onSelected;
        readonly Action<IReadOnlyList<UnityEngine.Object>> onMultipleSelected;
        readonly List<UnityEngine.Object> candidates = new();
        readonly List<UnityEngine.Object> visibleCandidates = new();
        readonly HashSet<UnityEngine.Object> selected = new();
        readonly VisualElement tabBar;
        readonly ListView resultsList;
        readonly ToolbarSearchField searchField;
        readonly Label selectionCount;
        ObjectDomains activeDomain;
        bool initialized;

        public ObjectPickerMenu(Type targetType, ObjectDomains initialDomain = ObjectDomains.Any,
            bool multiSelect = false, Action<UnityEngine.Object> onSelected = null,
            Action<IReadOnlyList<UnityEngine.Object>> onMultipleSelected = null)
        {
            if (targetType == null) throw new ArgumentNullException(nameof(targetType));
            if (targetType.ContainsGenericParameters ||
                (!typeof(UnityEngine.Object).IsAssignableFrom(targetType) && !targetType.IsInterface))
                throw new ArgumentException("Target type must be a closed Unity object type or interface.", nameof(targetType));

            validDomains.Add(initialDomain);
            if (initialDomain is ObjectDomains.Any)
            {
                validDomains.Add(ObjectDomains.Instance);
                validDomains.Add(ObjectDomains.Asset);
                validDomains.Add(ObjectDomains.ScriptableObject);
                validDomains.Add(ObjectDomains.Prefab);
            }
            else if (initialDomain is ObjectDomains.Asset)
            {
                validDomains.Add(ObjectDomains.Prefab);
                validDomains.Add(ObjectDomains.ScriptableObject);
            }

            if (targetType.IsAssignableTo<Component>() && validDomains.Contains(ObjectDomains.ScriptableObject))
                validDomains.Remove(ObjectDomains.ScriptableObject);

            this.targetType = targetType;
            this.validDomains = validDomains.Distinct().Select(ObjectDomain.ValidateDomain).ToList();
            if (this.validDomains.Count == 0) throw new ArgumentException("At least one valid domain is required.", nameof(validDomains));
            this.multiSelect = multiSelect;
            this.onSelected = onSelected;
            this.onMultipleSelected = onMultipleSelected;
            activeDomain = this.validDomains[0];

            style.flexGrow = 1;
            style.paddingLeft = 4;
            style.paddingRight = 4;
            style.paddingTop = 4;
            style.paddingBottom = 4;

            tabBar = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 4 } };
            foreach (ObjectDomains domain in this.validDomains)
                tabBar.Add(CreateDomainTab(domain));
            Add(tabBar);

            searchField = new ToolbarSearchField { name = "object-picker-search" };
            searchField.style.marginBottom = 4;
            searchField.RegisterValueChangedCallback(_ => RefreshVisibleCandidates());
            Add(searchField);

            resultsList = new ListView
            {
                selectionType = SelectionType.None,
                virtualizationMethod = CollectionVirtualizationMethod.FixedHeight,
                fixedItemHeight = EditorGUIUtility.singleLineHeight + 4,
                makeItem = CreateResultRow,
                bindItem = BindResultRow
            };
            resultsList.style.flexGrow = 1;
            Add(resultsList);

            if (multiSelect)
            {
                VisualElement footer = new() { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
                selectionCount = new Label("0 selected") { style = { flexGrow = 1 } };
                footer.Add(selectionCount);
                Button confirm = new(() => CompleteMultipleSelection()) { text = "Select" };
                footer.Add(confirm);
                Add(footer);
            }

            RegisterCallback<AttachToPanelEvent>(_ =>
            {
                if (initialized) return;
                initialized = true;
                RefreshCandidates();
            });
        }

        public event Action<UnityEngine.Object> SelectionMade;
        public event Action<IReadOnlyList<UnityEngine.Object>> MultipleSelectionMade;
        public Func<ObjectDomains, Type, IEnumerable<UnityEngine.Object>> CandidateProvider { get; set; }
        public Predicate<UnityEngine.Object> CandidateFilter { get; set; }
        public IReadOnlyList<ObjectDomains> ValidDomains => validDomains;
        public ObjectDomains ActiveDomain => activeDomain;
        public bool IsMultiSelect => multiSelect;
        public ListView ResultsList => resultsList;
        public ToolbarSearchField SearchField => searchField;
        public VisualElement DomainTabs => tabBar;

        public void RefreshCandidates()
        {
            IEnumerable<UnityEngine.Object> found = CandidateProvider != null
                ? CandidateProvider(activeDomain, targetType)
                : FindCandidates(activeDomain, targetType);
            candidates.Clear();
            if (found != null)
                candidates.AddRange(found.Where(IsValidCandidate).Distinct()
                    .OrderBy(candidate => candidate.name, StringComparer.OrdinalIgnoreCase));
            RefreshVisibleCandidates();
        }

        public void RefreshVisibleCandidates()
        {
            visibleCandidates.Clear();
            if (onSelected != null || !multiSelect) visibleCandidates.Add(null);
            string query = searchField.value;
            visibleCandidates.AddRange(candidates.Where(candidate => MatchesSearch(candidate, query)));
            resultsList.itemsSource = visibleCandidates;
            resultsList.Rebuild();
        }

        protected virtual IEnumerable<UnityEngine.Object> FindCandidates(ObjectDomains domain, Type type)
        {
            if (domain == ObjectDomains.Any)
            {
                return FindCandidates(ObjectDomains.Instance, type)
                    .Concat(FindCandidates(ObjectDomains.Asset, type));
            }

            List<UnityEngine.Object> found = new();
            if (domain == ObjectDomains.Instance)
                AddSceneObjects(found, type, false);
            if (domain == ObjectDomains.Prefab || domain == ObjectDomains.Asset)
                AddPrefabAssets(found, type);
            if (domain == ObjectDomains.ScriptableObject || domain == ObjectDomains.Asset)
                AddScriptableObjectAssets(found, type);
            if (domain == ObjectDomains.Asset)
                AddOtherAssets(found, type);
            return found;
        }

        protected virtual bool IsValidCandidate(UnityEngine.Object candidate)
        {
            return candidate != null && MatchesTarget(candidate, targetType) &&
                   (CandidateFilter == null || CandidateFilter(candidate));
        }

        protected virtual bool MatchesSearch(UnityEngine.Object candidate, string query)
        {
            return string.IsNullOrWhiteSpace(query) || candidate.name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        protected virtual VisualElement CreateResultRow()
        {
            Button row = new()
            {
                style = {
                    flexDirection = FlexDirection.Row,
                    alignItems = Align.Center,
                    paddingLeft = 2,
                    paddingRight = 2,
                    borderBottomWidth = 0,
                    borderTopWidth = 1,
                    borderLeftWidth = 0,
                    borderRightWidth = 0
                }
            };
            row.clicked += () => Select(row.userData as UnityEngine.Object);
            Image icon = new()
            {
                name = "icon",
                scaleMode = ScaleMode.ScaleToFit,
                style = { width = EditorGUIUtility.singleLineHeight, height = EditorGUIUtility.singleLineHeight, flexShrink = 0, marginRight = 4 }
            };
            Label label = new() { name = "label", style = { flexGrow = 1, unityTextAlign = TextAnchor.MiddleLeft } };
            Label domainLabel = new()
            {
                name = "domain",
                style = { minWidth = 94, flexShrink = 0, unityTextAlign = TextAnchor.MiddleRight }
            };
            row.Add(icon);
            row.Add(label);
            row.Add(domainLabel);
            return row;
        }

        protected virtual void BindResultRow(VisualElement element, int index)
        {
            UnityEngine.Object candidate = visibleCandidates[index];
            element.userData = candidate;
            element.Q<Image>("icon").image = candidate == null ? null : AssetPreview.GetMiniThumbnail(candidate);
            Label label = element.Q<Label>("label");
            label.text = candidate == null ? "None" : candidate.name;
            label.tooltip = candidate == null ? "Clear selection" : $"{candidate.name} ({candidate.GetType().Name})";
            element.Q<Label>("domain").text = candidate == null ? string.Empty : $"({GetSpecificDomain(candidate)})";
            element.EnableInClassList("selected", candidate != null && selected.Contains(candidate));
        }

        VisualElement CreateDomainTab(ObjectDomains domain)
        {
            ToolbarToggle tab = new() { text = domain.ToString(), value = domain == activeDomain };
            tab.RegisterValueChangedCallback(evt =>
            {
                if (!evt.newValue) return;
                activeDomain = domain;
                foreach (ToolbarToggle other in tabBar.Children())
                    other.SetValueWithoutNotify(other == tab);
                UpdateSelectionCount();
                RefreshCandidates();
            });
            return tab;
        }

        void Select(UnityEngine.Object candidate)
        {
            if (!multiSelect)
            {
                onSelected?.Invoke(candidate);
                SelectionMade?.Invoke(candidate);
                return;
            }

            if (candidate == null)
            {
                selected.Clear();
            }
            else if (!selected.Add(candidate))
            {
                selected.Remove(candidate);
            }
            UpdateSelectionCount();
            RefreshVisibleCandidates();
        }

        void CompleteMultipleSelection()
        {
            UnityEngine.Object[] values = selected.ToArray();
            onMultipleSelected?.Invoke(values);
            MultipleSelectionMade?.Invoke(values);
        }

        void UpdateSelectionCount()
        {
            if (selectionCount != null) selectionCount.text = $"{selected.Count} selected";
        }

        bool MatchesTarget(UnityEngine.Object candidate, Type type)
        {
            return candidate != null && type.IsInstanceOfType(candidate);
        }

        ObjectDomains GetSpecificDomain(UnityEngine.Object candidate)
        {
            GameObject gameObject = candidate as GameObject;
            if (candidate is Component component) gameObject = component.gameObject;
            if (gameObject != null)
            {
                if (PrefabUtility.IsPartOfPrefabAsset(gameObject)) return ObjectDomains.Prefab;
                if (gameObject.scene.IsValid()) return ObjectDomains.Instance;
            }
            if (candidate is ScriptableObject && EditorUtility.IsPersistent(candidate))
                return ObjectDomains.ScriptableObject;
            return ObjectDomains.Asset;
        }

        void AddSceneObjects(List<UnityEngine.Object> found, Type type, bool componentsOnly)
        {
            if (!componentsOnly && (type == typeof(GameObject) || type == typeof(UnityEngine.Object)))
                AddMatchingSceneObjects(found, Resources.FindObjectsOfTypeAll<GameObject>(), type);

            if (typeof(Component).IsAssignableFrom(type))
                AddMatchingSceneObjects(found, Resources.FindObjectsOfTypeAll(type), type);
            else if (type.IsInterface || type == typeof(UnityEngine.Object) || componentsOnly)
                AddMatchingSceneObjects(found, Resources.FindObjectsOfTypeAll<Component>(), type);
        }

        void AddMatchingSceneObjects(List<UnityEngine.Object> found, IEnumerable<UnityEngine.Object> candidates, Type type)
        {
            foreach (UnityEngine.Object candidate in candidates)
            {
                if (candidate is Component component)
                {
                    if (!component.gameObject.scene.IsValid() || !component.gameObject.scene.isLoaded) continue;
                }
                else if (candidate is GameObject gameObject)
                {
                    if (!gameObject.scene.IsValid() || !gameObject.scene.isLoaded) continue;
                }
                else continue;

                if (MatchesTarget(candidate, type)) found.Add(candidate);
            }
        }

        void AddPrefabAssets(List<UnityEngine.Object> found, Type type)
        {
            bool wantsComponent = typeof(Component).IsAssignableFrom(type) || type.IsInterface;
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) continue;

                if (wantsComponent)
                    AddRootComponents(found, prefab, type);
                else if (MatchesTarget(prefab, type))
                    found.Add(prefab);
            }
        }

        void AddRootComponents(List<UnityEngine.Object> found, GameObject prefab, Type type)
        {
            foreach (Component component in prefab.GetComponents(type))
                if (component != null) found.Add(component);
        }

        void AddMatchingComponents(List<UnityEngine.Object> found, GameObject prefab, Type type)
        {
            foreach (Component component in prefab.GetComponentsInChildren<Component>(true))
                if (component != null && type.IsInstanceOfType(component)) found.Add(component);
        }

        void AddPrefabComponents(List<UnityEngine.Object> found, Type type)
        {
            if (!typeof(Component).IsAssignableFrom(type) && !type.IsInterface) return;

            foreach (string guid in AssetDatabase.FindAssets("t:Prefab"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab != null) AddMatchingComponents(found, prefab, type);
            }
        }

        void AddScriptableObjectAssets(List<UnityEngine.Object> found, Type type)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:ScriptableObject"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
                    if (asset is ScriptableObject && MatchesTarget(asset, type)) found.Add(asset);
            }
        }

        void AddOtherAssets(List<UnityEngine.Object> found, Type type)
        {
            if (typeof(ScriptableObject).IsAssignableFrom(type) || typeof(Component).IsAssignableFrom(type) || type.IsInterface)
                return;

            string filter = type == typeof(UnityEngine.Object) ? string.Empty : $"t:{type.Name}";
            foreach (string guid in AssetDatabase.FindAssets(filter))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
                    if (!(asset is GameObject) && MatchesTarget(asset, type)) found.Add(asset);
            }
        }
    }

    public class ObjectPickerPopup : PopupWindowContent
    {
        public ObjectPickerMenu Menu { get; }

        public ObjectPickerPopup(ObjectPickerMenu menu)
        {
            Menu = menu ?? throw new ArgumentNullException(nameof(menu));
            Menu.SelectionMade += _ => editorWindow?.Close();
            Menu.MultipleSelectionMade += _ => editorWindow?.Close();
        }

        public ObjectPickerPopup(Type targetType, ObjectDomains domain = ObjectDomains.Any,
            bool multiSelect = false, Action<UnityEngine.Object> onSelected = null,
            Action<IReadOnlyList<UnityEngine.Object>> onMultipleSelected = null)
            : this(new ObjectPickerMenu(targetType, domain, multiSelect, onSelected, onMultipleSelected)) { }

        public override Vector2 GetWindowSize() => new(360, 420);
        public override VisualElement CreateGUI() => Menu;
    }

}
