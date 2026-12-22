using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace SLS.ObjectUtilities.Editor
{
    [CustomPropertyDrawer(typeof(IObjectWrapper), true)]
    public class ObjectWrapperEditor : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            SerializedProperty serial = property.FindPropertyRelative("serializedObject");
            IObjectWrapper literal = (IObjectWrapper)property.boxedValue;

            ObjectField field = new(property.displayName)
            {
                allowSceneObjects = literal.Domain is ObjectDomain.Domains.Any or ObjectDomain.Domains.Instance,
                objectType = literal.UnityType
            };
            field.BindProperty(serial);

            ObjectPickerMenu PickerMenu = new(literal.TargetType, literal.Domain, onSelected: Set);

            void Set(UnityEngine.Object v)
            {
                serial.objectReferenceValue = v;
                serial.serializedObject.ApplyModifiedProperties();
            }

            VisualElement objectCircle = field.Q<VisualElement>(classes: "unity-object-field__selector");
            if (objectCircle != null)
            {
                objectCircle.RegisterCallback<MouseDownEvent>(evt =>
                {
                    if (evt.button != 0) return;

                    evt.StopImmediatePropagation();
                    PickerMenu.Show(field.worldBound);
                }, TrickleDown.TrickleDown);
            }
            VisualElement objectWords = field.Q<VisualElement>(classes: "unity-object-field-display");
            if (objectWords != null)
            {
                Label intTypeLabel = new(literal.TargetType.Name)
                {
                    style =
                    {
                        paddingTop = 1,
                        paddingLeft = 0,
                        paddingRight = 0,
                        unityFontStyleAndWeight = FontStyle.Italic
                    }
                };
                objectWords.Add(intTypeLabel);
            }


            return field;
        }
    }

    public class ObjectPickerMenu : VisualElement
    {
        public void Show(Rect worldBound) => UnityEditor.PopupWindow.Show(worldBound, new ObjectPickerPopup(this));

        readonly Type targetType;
        readonly List<ObjectDomain.Domains> validDomains = new();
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
        ObjectDomain.Domains activeDomain;
        bool initialized;

        public ObjectPickerMenu(Type targetType, ObjectDomain.Domains initialDomain = ObjectDomain.Domains.Any,
            bool multiSelect = false, Action<UnityEngine.Object> onSelected = null,
            Action<IReadOnlyList<UnityEngine.Object>> onMultipleSelected = null)
        {
            if (targetType == null) throw new ArgumentNullException(nameof(targetType));
            if (targetType.ContainsGenericParameters ||
                (!typeof(UnityEngine.Object).IsAssignableFrom(targetType) && !targetType.IsInterface))
                throw new ArgumentException("Target type must be a closed Unity object type or interface.", nameof(targetType));

            validDomains.Add(initialDomain);
            if (initialDomain is ObjectDomain.Domains.Any)
            {
                validDomains.Add(ObjectDomain.Domains.Instance);
                validDomains.Add(ObjectDomain.Domains.Asset);
                validDomains.Add(ObjectDomain.Domains.ScriptableObject);
                validDomains.Add(ObjectDomain.Domains.Prefab);
            }
            else if (initialDomain is ObjectDomain.Domains.Asset)
            {
                validDomains.Add(ObjectDomain.Domains.Prefab);
                validDomains.Add(ObjectDomain.Domains.ScriptableObject);
            }

            if (targetType.IsAssignableTo<Component>() && validDomains.Contains(ObjectDomain.Domains.ScriptableObject))
                validDomains.Remove(ObjectDomain.Domains.ScriptableObject);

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
            foreach (ObjectDomain.Domains domain in this.validDomains)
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
        public Func<ObjectDomain.Domains, Type, IEnumerable<UnityEngine.Object>> CandidateProvider { get; set; }
        public Predicate<UnityEngine.Object> CandidateFilter { get; set; }
        public IReadOnlyList<ObjectDomain.Domains> ValidDomains => validDomains;
        public ObjectDomain.Domains ActiveDomain => activeDomain;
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

        protected virtual IEnumerable<UnityEngine.Object> FindCandidates(ObjectDomain.Domains domain, Type type)
        {
            if (domain == ObjectDomain.Domains.Any)
            {
                return FindCandidates(ObjectDomain.Domains.Instance, type)
                    .Concat(FindCandidates(ObjectDomain.Domains.Asset, type));
            }

            List<UnityEngine.Object> found = new();
            if (domain == ObjectDomain.Domains.Prefab || domain == ObjectDomain.Domains.Asset)
                AddPrefabAssets(found, type);
            if (domain == ObjectDomain.Domains.ScriptableObject || domain == ObjectDomain.Domains.Asset)
                AddScriptableObjectAssets(found, type);
            if (domain == ObjectDomain.Domains.Asset)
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
            Button row = new() { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, paddingLeft = 2, paddingRight = 2 } };
            row.clicked += () => Select(row.userData as UnityEngine.Object);
            Image icon = new()
            {
                name = "icon",
                scaleMode = ScaleMode.ScaleToFit,
                style = { width = EditorGUIUtility.singleLineHeight, height = EditorGUIUtility.singleLineHeight, flexShrink = 0, marginRight = 4 }
            };
            Label label = new() { name = "label", style = { flexGrow = 1, unityTextAlign = TextAnchor.MiddleLeft } };
            row.Add(icon);
            row.Add(label);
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
            element.EnableInClassList("selected", candidate != null && selected.Contains(candidate));
        }

        VisualElement CreateDomainTab(ObjectDomain.Domains domain)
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

        public ObjectPickerPopup(Type targetType, ObjectDomain.Domains domain = ObjectDomain.Domains.Any,
            bool multiSelect = false, Action<UnityEngine.Object> onSelected = null,
            Action<IReadOnlyList<UnityEngine.Object>> onMultipleSelected = null)
            : this(new ObjectPickerMenu(targetType, domain, multiSelect, onSelected, onMultipleSelected)) { }

        public override Vector2 GetWindowSize() => new(360, 420);
        public override VisualElement CreateGUI() => Menu;
    }

}
