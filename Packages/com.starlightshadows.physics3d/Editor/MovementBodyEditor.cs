using SLS.ObjectUtilities.Editor;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.Rendering.VirtualTexturing;
using UnityEngine.UIElements;
using static SLS.Physics3D.MovementBody;

namespace SLS.Physics3D.Editor
{
    [CustomEditor(typeof(MovementBody), true)]
    public class MovementBodyEditor : UnityEditor.Editor
    {
        MovementBody This;

        public TabView TabView;
        public Tab ConfigTab;
        public Tab ActiveTab;
        public Tab DebugTab;

        public Label ResolverLabel;
        public Label LVelocityLabel;
        public Label GVelocityLabel;
        public Label DirectionLabel;
        public Label RotationLabel;
        public Label RotationQLabel;
        public Label GroundStateLabel;
        public Label AnchorLabel;

        protected bool generateFurtherDefaults = true;

        private bool _subscribedToUpdate = false;

        public override VisualElement CreateInspectorGUI()
        {
            VisualElement root = new();

            This = (MovementBody)target;
            SLS.ObjectUtilities.Editor.HeaderComponentDrawer.ComponentHeader header = new(This, root);
            header.AddDirectlyTo(root);

            #region Create Serialized Objects

            root.Add(new PropertyField(serializedObject.FindBackingField(nameof(MovementBody.RB))));
            root.Add(new PropertyField(serializedObject.FindBackingField(nameof(MovementBody.Collider))));
            root.Add(new PropertyField(serializedObject.FindBackingField(nameof(MovementBody.NavAgent))));
            root.Add(new PropertyField(serializedObject.FindBackingField(nameof(MovementBody.Velocity))));
            root.Add(new PropertyField(serializedObject.FindBackingField(nameof(MovementBody.Direction))));
            root.Add(new PropertyField(serializedObject.FindBackingField(nameof(MovementBody.Anchor))));
            root.Add(new PropertyField(serializedObject.FindBackingField(nameof(MovementBody.Debug))));

            #endregion

            TabView = new();
            root.Add(TabView);
            MakeConfigTab();
            MakeActiveTab();
            MakeDebugTab();

            // Setup update loop for runtime info when in Play Mode
            void SubscribeUpdate()
            {
                if (_subscribedToUpdate) return;
                EditorApplication.update += EditorUpdate;
                _subscribedToUpdate = true;
            }
            void UnsubscribeUpdate()
            {
                if (!_subscribedToUpdate) return;
                EditorApplication.update -= EditorUpdate;
                _subscribedToUpdate = false;
            }

            // Initial subscription if playing
            if (EditorApplication.isPlaying) SubscribeUpdate();
            else UnsubscribeUpdate();

            // When inspector is created, also ensure we react to play mode changes to start/stop updating
            EditorApplication.playModeStateChanged += (state) =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode)
                {
                    if (ActiveTab == null) MakeActiveTab();
                    if (DebugTab == null) MakeDebugTab();
                    SubscribeUpdate();
                }
                else if (state == PlayModeStateChange.ExitingPlayMode || state == PlayModeStateChange.EnteredEditMode)
                {
                    if (ActiveTab != null)
                    {
                        TabView.Remove(ActiveTab);
                        ActiveTab = null;
                    }
                    if (DebugTab != null)
                    {
                        TabView.Remove(DebugTab);
                        DebugTab = null;
                    }
                    UnsubscribeUpdate();
                }
            };

            return root;
        }

        public virtual void MakeConfigTab()
        {
            ConfigTab = new("Config");
            ConfigTab.tabHeader.style.flexGrow = 1;
            TabView.Add(ConfigTab);

            ConfigTab.Add(new PropertyField(serializedObject.FindBackingField(nameof(MovementBody.groundResolver))));
            ConfigTab.Add(new PropertyField(serializedObject.FindBackingField(nameof(MovementBody.airResolver))));
            ConfigTab.Add(new PropertyField(serializedObject.FindBackingField(nameof(MovementBody.resolvers))));
            ConfigTab.Add(new PropertyField(serializedObject.FindBackingField(nameof(MovementBody.maxPhysicsSteps))));
            ConfigTab.Add(new PropertyField(serializedObject.FindBackingField(nameof(MovementBody.defaultCheckBuffer))));

            SerializedObject velocity = new(serializedObject.FindBackingField(nameof(MovementBody.Velocity)).objectReferenceValue);
            Toggle allowBackwordsToggle = new("Allow Backwards Velocity");
            allowBackwordsToggle.BindProperty(velocity.FindProperty(nameof(BodyVelocity.allowBackwards)));
            ConfigTab.Add(allowBackwordsToggle);


            Foldout AnglesFoldout = new()
            {
                text = "Angle Thresholds",
                value = false,
            };
            ConfigTab.Add(AnglesFoldout);
            SerializedObject direction = new(serializedObject.FindBackingField(nameof(MovementBody.Direction)).objectReferenceValue);

            void MakeAngleField(string name, string prop, string tooltip)
            {
                FloatField field = new()
                {
                    label = name,
                    tooltip = tooltip
                };
                field.BindProperty(direction.FindBackingField(prop));
                AnglesFoldout.Add(field);
            }
            MakeAngleField("Slope", nameof(BodyDirection.angleSlope), 
                "The minimum Angle from this Body's UP direction that is considered a slope rather than just a floor.");
            MakeAngleField("Standable", nameof(BodyDirection.angleStandable),
                "The minimum Angle from this Body's UP direction that is considered standable.");
            MakeAngleField("Wall", nameof(BodyDirection.angleWall),
                "The minimum Angle from this Body's UP direction that is considered a wall rather than a slope.");
            MakeAngleField("OverSlope", nameof(BodyDirection.angleInvertedSlope),
                "The minimum Angle from this Body's UP direction that is considered an inverted slope rather than a wall.");
            MakeAngleField("Ceiling", nameof(BodyDirection.angleCeiling),
                "The minimum Angle from this Body's UP direction that is considered a ceiling.");

            //SerializedObject debug = new(serializedObject.FindBackingField(nameof(MovementBody.Debug)).objectReferenceValue);
            //ConfigTab.Add(new PropertyField(debug.FindProperty(nameof(BodyDebug.maxHitDisplays))));

            if (!generateFurtherDefaults) return;
            SerializedProperty find = serializedObject.GetIterator();
            find.NextVisible(true);
            while (find.NextVisible(false)) if (find.name == nameof(Debug).BackingField()) break;
            while (find.NextVisible(false)) ConfigTab.Add(new PropertyField(find));
        }
        public virtual void MakeActiveTab()
        {
            if (!Application.isPlaying) return;
            ActiveTab = new("Active");
            ActiveTab.tabHeader.style.flexGrow = 1;
            TabView.Add(ActiveTab);

            ResolverLabel = CreateDisplayRow("Resolver:");
            LVelocityLabel = CreateDisplayRow("Local Velocity:");
            GVelocityLabel = CreateDisplayRow("Global Velocity:");
            DirectionLabel = CreateDisplayRow("Direction:");
            RotationLabel = CreateDisplayRow("Rotation:");
            RotationQLabel = CreateDisplayRow("Quaternion:");
            GroundStateLabel = CreateDisplayRow("Ground State:");
            AnchorLabel = CreateDisplayRow("Current Anchor:");
        }
        public virtual void MakeDebugTab()
        {
            if (!Application.isPlaying) return;
            DebugTab = new("Debug");
            DebugTab.tabHeader.style.flexGrow = 1;
            TabView.Add(DebugTab);

            Toggle String = new("Debug String Builder");
            String.RegisterValueChangedCallback(ev => This.Debug.DisplayDebugString = ev.newValue);
            DebugTab.Add(String);

            Toggle Sweeps = new("Body Sweeps");
            String.RegisterValueChangedCallback(ev => This.Debug.DisplaySweeps = ev.newValue);
            DebugTab.Add(Sweeps);

            Toggle Hits = new("Collision Normals");
            String.RegisterValueChangedCallback(ev => This.Debug.DisplayHitNormals = ev.newValue);
            DebugTab.Add(Hits);

            Toggle Jumps = new("Jump Marker");
            String.RegisterValueChangedCallback(ev => This.Debug.DisplayJumpMarker = ev.newValue);
            DebugTab.Add(Jumps);

            Toggle Nav = new("Closest Nav Mesh Edge");
            String.RegisterValueChangedCallback(ev => This.Debug.DisplayClosestNavEdge = ev.newValue);
            DebugTab.Add(Nav);
        }

        public Label CreateDisplayRow(string name)
        {
            VisualElement row = new();
            row.style.flexDirection = FlexDirection.Row;
            Label label = new(name);
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.width = new Length(30, LengthUnit.Percent);
            Label result = new("Value");
            label.style.unityFontStyleAndWeight = FontStyle.Italic;
            result.style.width = new Length(70, LengthUnit.Percent);
            row.Add(label);
            row.Add(result);
            ActiveTab.Add(row);
            return result;
        }

        private void OnDisable()
        {
            if (_subscribedToUpdate)
            {
                EditorApplication.update -= EditorUpdate;
                _subscribedToUpdate = false;
            }
        }

        private void EditorUpdate()
        {
            if (serializedObject == null) return;
            if (This == null) return;
            if (!This.enabled) return;

            // Update textual info; guard with try/catch to avoid throwing during domain reloads
            try
            {
                ResolverLabel.text = This.Resolver.GetType().Name.Replace("PhysResolver", "");
                LVelocityLabel.text = $" F:{This.Velocity.f}, U:{This.Velocity.u}, S:{This.Velocity.s}";
                GVelocityLabel.text = $" X:{This.Velocity.x}, Y:{This.Velocity.y}, Z:{This.Velocity.z}";
                DirectionLabel.text = This.Direction.Value.ToString("F3");
                RotationLabel.text = This.Direction.Rotation.ToString("F3");
                RotationQLabel.text = This.Direction.RotationQ.ToString("F2");
                GroundStateLabel.text = This.Anchor.ToString();
                AnchorLabel.text = This.Anchor.AnchorPoint.collider != null
                    ? $"{This.Anchor.AnchorPoint.normal.ToString("F2")}({This.Anchor.AnchorPoint.collider.gameObject.name})"
                    : This.Anchor.AnchorPoint.normal.ToString("F2");
            }
            catch
            {
                // swallow exceptions during assembly reloads / domain changes
            }
        }

    }
}
