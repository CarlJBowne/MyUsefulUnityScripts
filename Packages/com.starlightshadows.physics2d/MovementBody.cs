using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using SLS.ObjectUtilities;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UIElements;
using System.Linq;

#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.UIElements;
#endif

namespace SLS.Physics2D
{
    /// <summary>
    /// Core Moving Body component that owns per-entity physics state and delegates movement
    /// resolution to modular <see cref="PhysicsResolver"/> implementations. <br/>
    /// This component centralizes the Rigidbody2D/Collider2D/NavMeshAgent integration, exposes
    /// the high-level physical concepts (velocity, ground state, facing direction), and
    /// coordinates resolver selection and invocation each FixedUpdate.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
    [RequireComponent(typeof(BodyVelocity), typeof(BodyDirection), typeof(BodyAnchor))]
    public partial class MovementBody : MonoBehaviour
    {
        protected virtual void FixedUpdate()
        {
            if (DISABLE_PHYSICS_BODIES) return;

#if UNITY_EDITOR
            if (Debug.DisplayDebugString)
            {
                Debug.ResetDebugString();
                //DebugRR.DebugTextOverlay.ClearText();
            }
            if (Debug.DisplaySweeps) Debug.ClearSweeps();
#endif

            CancelResolverContinuance();

            RB.linearVelocity = Vector2.zero;
            RB.angularVelocity = 0;

            //movementTargetPosition = RB.position;
            //resolvingMovement = true;
            //try
            //{
            Resolver?.FixedUpdateFormer();

            Vector2 stepZeroVelocity = Velocity.Global * Time.fixedDeltaTime;

            Step = 0;
            if (stepZeroVelocity.sqrMagnitude > 500) stepZeroVelocity = Vector2.zero;

            Resolver?.Move(stepZeroVelocity, Anchor.Normal);
            Resolver?.FixedUpdateLatter();
            //}
            //finally
            //{
            //    resolvingMovement = false;
            //}

            //if (Velocity.y <= 0)
            //{
            //    if (Ground.Check(out AnchorPoint groundHit))
            //    {
            //        if (!Ground)
            //        {
            //            Ground.Land(groundHit);
            //            Velocity.y = 0;
            //        }
            //    }
            //    else if (Ground) Ground.UnLand(GroundState.Hangtime);
            //}

            //if (Debug.DisplayDebugString) DebugRR.DebugTextOverlay.SetText(Debug);

        }

        [field: SerializeField] public List<PhysicsResolver> resolvers { get; private set; } = new();
        /// <summary>
        /// The default grounded <see cref="PhysicsResolver"/>, the first one it will attempt to use in any grounded situation.
        /// </summary>
        [field: SerializeField] public PhysicsResolver.GroundType groundResolver { get; private set; }
        /// <summary>
        /// The root Airborne PhysicsResolver, the first one it will attempt to use in airborne situations.
        /// </summary>
        [field: SerializeField] public PhysicsResolver.AirType airResolver { get; private set; }

        [Tooltip("The minimum distance this body keeps from colliders while moving.")]
        [SerializeField, Min(0f)] private float skinDistance = 0.02f;
        public float SkinDistance => Mathf.Max(0f, skinDistance);

        [Tooltip("The maximum amount of steps this resolver allows.")]
        [SerializeField] public int maxPhysicsSteps = 6;

        #region Resolvers

        public PhysicsResolver Resolver => resolver;
        private PhysicsResolver resolver = null;
        public bool SelectGroundResolver() => SelectResolver(groundResolver);
        public bool SelectAirResolver() => SelectResolver(airResolver);
        public bool SelectResolver(bool airborne) => SelectResolver(airborne ? airResolver : groundResolver);
        public bool SelectResolver(PhysicsResolver newResolver)
        {
            if (newResolver == Resolver || newResolver == null) return false;

            PhysicsResolver prev = Resolver;
            bool result = newResolver.TryEnter(ref resolver);
            if (prev == resolver) return false;
            prev?.OnExit();
            return result;
        }

        public BodyType bodyType => groundResolver && airResolver ? BodyType.Multi
            : groundResolver ? BodyType.AnchoredOnly
            : BodyType.UnAnchoredOnly;
        public enum BodyType
        {
            Multi,
            AnchoredOnly,
            UnAnchoredOnly,
        }

        /// <summary>
        /// The amount of MoveSteps this <see cref="MovementBody"/> has gone through in this FixedUpdate sharedacross / all of its <see cref="PhysicsResolver"/>s
        /// </summary>
        public int Step
        { get; internal set; } = 0;

        #endregion

        #region Sweeps

        /// <summary>
        /// Performs a sweep test using the internal Rigidbody2D to determine whether this
        /// body would collide when translated by <paramref name="offset"/>. Optionally
        /// supports a temporary origin for the sweep.
        /// </summary>
        /// <param name="offset">The desired translation vector to sweep along.</param>
        /// <param name="hit">Outputs a hit whose distance is the safe travel distance after applying this body's skin distance.</param>
        /// <param name="tempOrigin">An optional temporary origin to perform the sweep from instead of the current RB position.</param>
        /// <param name="queryTriggerInteraction">Whether the sweep should hit trigger Collider2Ds. Defaults to Ignore.</param>
        /// <returns>True if the sweep detected a Collider2D, otherwise false.</returns>
        public PhysicsSweep Sweep(Vector2 offset, Vector2 skinDirection = default, Vector2? tempOrigin = null)
        {
            if (offset.sqrMagnitude <= Mathf.Epsilon) return PhysicsSweep.Default;

            Vector2 direction = offset.normalized;

            Vector2 origin = tempOrigin ?? (Position + (skinDirection * (Mathf.Epsilon + Mathf.Epsilon + Mathf.Epsilon)));

            sweepHits.Clear();
            bool didHit = RB.Cast(origin, RB.rotation, offset.normalized, filter, sweepHits, offset.magnitude) > 0;

            for (int i = sweepHits.Count - 1; i >= 0; i--)
            {
                float dot = Vector2.Dot(direction, sweepHits[i].normal);
                if (dot >= -Mathf.Epsilon)
                    sweepHits.RemoveAt(i);
            }

            if (sweepHits.Count == 0) didHit = false;

            Vector2 targetNorm = default;

            if (sweepHits.Count == 0) didHit = false;
            else
            {
                targetNorm = new(
                    sweepHits[0].normal.x.Abs() > Mathf.Epsilon ? sweepHits[0].normal.x : 0,
                    sweepHits[0].normal.y.Abs() > Mathf.Epsilon ? sweepHits[0].normal.y : 0);
            }
#if UNITY_EDITOR
            if (Debug.DisplaySweeps)
            {
                var display = new BodyDebug.SweepTestDisplay()
                {
                    origin = origin, //movementTargetPosition,
                    direction = offset,
                    hit = didHit,
                    hitDistance = didHit ? sweepHits[0].distance : -1,
                    hitNormal = didHit ? sweepHits[0].normal : default
                };
                Debug.Add(display);
            }
#endif

            if (!didHit) return PhysicsSweep.Default;

            RaycastHit2D nearest = sweepHits[0];
            float safeDistance = Mathf.Max(0f, nearest.distance - SkinDistance);
            return new()
            {
                hit = true,
                distance = safeDistance,
                normal = targetNorm,
                angle = Direction.Angle(nearest.normal),
                collisions = new(sweepHits),
                input = offset,
                leftover = offset - (direction * safeDistance),
                anchorPoint = new(nearest.point, nearest.normal, nearest.collider)
            };
        }

        public bool Sweep(Vector2 offset, out PhysicsSweep result, Vector2 skinDirection = default, Vector2? tempOrigin = null)
        {
            result = Sweep(offset, skinDirection, tempOrigin);
            return result.hit;
        }

        private readonly List<RaycastHit2D> sweepHits = new();
        private readonly List<Collider2D> nearbyColliders = new();
        //private Vector2 movementTargetPosition;
        //private bool resolvingMovement;

        public ContactFilter2D filter = new()
        {
            useLayerMask = false,
            useDepth = true,
            useNormalAngle = false,
            minDepth = 0,
            maxDepth = 100,
        };
        #endregion

        #region LifeCycle and Components

        [field: SerializeField, HeaderComponent, Required, HideComponent, InlineComponent] 
        public Rigidbody2D RB { get; internal set; }
        [field: SerializeField, HeaderComponent, Required, HideComponent, InlineComponent] 
        public Collider2D Collider { get; internal set; }

        /// <summary>
        /// The current velocity container for this body. Contains both local (f/s/u) and
        /// global (x/y/z) representations and helper methods to keep them in sync.
        /// </summary>
        [field: SerializeField, HeaderComponent, Required, HideComponent(true)] public BodyVelocity Velocity { get; private set; }
        /// <summary>
        /// Current <see cref="BodyAnchor"/> for this body. Tracks whether the body is grounded, the
        /// anchor point (surface normal/point/Collider2D) and exposes checks for ledges and
        /// slope limits.
        /// </summary>
        [field: SerializeField, HeaderComponent, Required, HideComponent(true)] public BodyAnchor Anchor { get; private set; } = new();
        /// <summary>
        /// Direction helper that represents the local forward vector used for local
        /// velocity computations and rotation helpers.
        /// </summary>
        [field: SerializeField, HeaderComponent, Required, HideComponent(true)] public BodyDirection Direction { get; private set; }
        /// <summary>
        /// Debug Data container for this body. Used to store and display useful debug information
        /// </summary>
        [field: SerializeField, HeaderComponent, HideComponent(true)] public BodyDebug Debug { get; private set; } = new();


        /// <summary>
        /// Unity Reset callback used to initialize related components when the component
        /// is first added or when Reset is invoked in the editor.
        /// </summary>
        protected virtual void Reset() => this.ResetComponents();

        /// <summary>
        /// Unity Awake lifecycle event. Ensures required components exist, initializes
        /// subcomponents and resolves any initial ground snap.
        /// </summary>
        protected virtual void Awake()
        {
            if (RB == null) RB = GetComponent<Rigidbody2D>();
            if (Collider == null) Collider = GetComponent<Collider2D>();

            if (resolvers.Count == 0) resolvers = gameObject.GetComponents<PhysicsResolver>().ToList();
            for (int i = 0; i < resolvers.Count; i++) if (resolvers[i]) resolvers[i].OnStart();

            if (groundResolver && Anchor.InstantSnapToFloor(out _, 0.1f)) { }
            else if (airResolver && SelectAirResolver()) { }
            else if (resolvers.Count > 0 && resolvers[0] && resolvers[0].TryEnter(ref resolver)) { }
            else
            {
                resolver = null;
                enabled = false;
            }
        }

        void OnEnable()
        {
            RB.bodyType = RigidbodyType2D.Kinematic;
            RB.simulated = true;
            RB.gravityScale = 0;
            Collider.enabled = true;
            //EnforceSkinDistance();
            SelectGroundResolver();
        }
        void OnDisable()
        {
            RB.bodyType = RigidbodyType2D.Kinematic;
            RB.simulated = false;
            RB.gravityScale = 0;
            Collider.enabled = false;
            SelectResolver(null);
        }

        public void Enable(Vector2? atPosition, Vector2? withDirection)
        {
            if (atPosition.HasValue) Position = atPosition.Value;
            if (withDirection.HasValue) Direction.Set(withDirection.Value);
            enabled = true;
        }


        #endregion LifeCycle

        #region Physicals

        /// <summary>
        /// Gets or sets the position of the character.
        /// </summary>
        public Vector2 Position
        {
            get => enabled
                ? /*resolvingMovement ? movementTargetPosition :*/ RB.position
                : transform.position;
            set
            {
                if (enabled)
                {
                    RB.position = value;
                    //RB.position = ConstrainPosition(value);
                    //EnforceSkinDistance();
                }
                else
                {
                    transform.position = value;
                    RB.position = value;
                    RB.MovePosition(value);
                }
            }
        }

        private Vector2 ConstrainPosition(Vector2 target)
        {
            if (RB == null || Collider == null || !Collider.enabled || SkinDistance <= 0f)
                return target;

            Vector2 displacement = target - RB.position;
            if (displacement.sqrMagnitude <= Mathf.Epsilon)
                return target;

            PhysicsSweep hit = Sweep(displacement);
            return hit
                ? RB.position + displacement.normalized * hit.distance
                : target;
        }

        internal void EnforceSkinDistance()
        {
            if (RB == null || Collider == null || !Collider.enabled || SkinDistance <= 0f)
                return;

            for (int pass = 0; pass < 4; pass++)
            {
                Bounds bounds = Collider.bounds;
                nearbyColliders.Clear();
                UnityEngine.Physics2D.OverlapBox(
                    bounds.center,
                    bounds.size + Vector3.one * (SkinDistance * 2f),
                    0f,
                    filter,
                    nearbyColliders);

                bool adjusted = false;
                for (int i = 0; i < nearbyColliders.Count; i++)
                {
                    Collider2D other = nearbyColliders[i];
                    if (!other || other == Collider || other.attachedRigidbody == RB)
                        continue;

                    ColliderDistance2D separation = Collider.Distance(other);
                    if (separation.distance >= SkinDistance)
                        continue;

                    Vector2 away = separation.pointA - separation.pointB;
                    if (away.sqrMagnitude <= Mathf.Epsilon)
                        away = (Vector2)Collider.bounds.center - (Vector2)other.bounds.center;
                    if (away.sqrMagnitude <= Mathf.Epsilon)
                        away = Vector2.up;

                    RB.position += away.normalized * (SkinDistance - separation.distance);
                    adjusted = true;
                }

                if (!adjusted)
                    return;
            }
        }

        /// <summary>
        /// The center of the Collider2D for this body.
        /// </summary>
        public Vector2 Center => Position +
            (Collider is CapsuleCollider2D cap ? cap.offset
            : Collider is BoxCollider2D box ? box.offset
            : Collider is CircleCollider2D sph ? sph.offset
            : Vector2.zero
            );
        public Vector2 Offset =>
              Collider is CapsuleCollider2D cap ? cap.offset
            : Collider is BoxCollider2D box ? box.offset
            : Collider is CircleCollider2D sph ? sph.offset
            : Vector2.zero
            ;

        /// <summary>
        /// Handles collision events with other objects.
        /// </summary>
        /// <param name="collision">The collision information.</param>
        /// <summary>
        /// Unity collision callback. Used to detect immediate contacts that should
        /// influence vertical velocity and potential landing when coming into contact
        /// with a surface during an airborne state.
        /// </summary>
        /// <param name="collision">Collision information provided by Unity.</param>
        protected virtual void OnCollisionEnter2D(Collision2D collision)
        {
            ContactPoint2D contact = collision.GetContact(0);
            if (Anchor.Airborne && Anchor.Rising && Direction.Angle(contact.normal) is AnchorPoint.Angle.Ceiling)
                Velocity.y = 0;
            else Anchor.Land(contact);
        }

        /// <summary>
        /// Called by <see cref="BodyAnchor"/> when this body lands on a surface.
        /// Override to perform game-specific landing behavior. The default implementation
        /// will re-evaluate the active resolver.
        /// </summary>
        /// <param name="wasntGrounded">True if the body was previously not grounded.</param>
        /// <param name="objectChange">True if the Collider2D surface changed since last ground.</param>
        public virtual void OnAnchor(bool wasntGrounded, bool objectChange)
        {
            Velocity.y = 0;
            SelectGroundResolver();
        }

        /// <summary>
        /// Called by <see cref="BodyAnchor"/> when this body leaves the ground. Override
        /// to perform game-specific airborne entry behavior. The default implementation
        /// will re-evaluate the active resolver.
        /// </summary>
        /// <param name="newValue">The new ground state value being transitioned to.</param>
        public virtual void OnDeanchor() => SelectAirResolver();

        public virtual void WalkOff() => Anchor.DeAnchor();

        protected bool cancelResolverContinuance = false;
        public bool CancelResolverContinuance(bool set = false)
        {
            if (set) cancelResolverContinuance = true;
            return cancelResolverContinuance;
        }

        public virtual void CollisionOverride(ref PhysicsSweep payload)
        { for (int i = 0; i < collisionOverrides.Count; i++) collisionOverrides[i].CollisionOverride(ref payload); }

        public List<ICollisionOverride> collisionOverrides { get; private set; } = new();

        #endregion

        public static bool DISABLE_PHYSICS_BODIES = false;

#if UNITY_EDITOR
        private void OnDrawGizmos() => Debug.DisplayGizmos();

        [ContextMenu("GetResolvers")]
        void GetResolvers() => resolvers = GetComponents<PhysicsResolver>().ToList();

        [CustomEditor(typeof(MovementBody), true)]
        public class Editor : UnityEditor.Editor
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
                This = (MovementBody)target;

                TabView = new();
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

                return TabView;
            }

            public virtual void MakeConfigTab()
            {
                ConfigTab = new("Config");
                ConfigTab.tabHeader.style.flexGrow = 1;
                TabView.Add(ConfigTab);

                ConfigTab.Add(new PropertyField(serializedObject.FindBackingField(nameof(groundResolver))));
                ConfigTab.Add(new PropertyField(serializedObject.FindBackingField(nameof(airResolver))));
                ConfigTab.Add(new PropertyField(serializedObject.FindBackingField(nameof(resolvers))));
                ConfigTab.Add(new PropertyField(serializedObject.FindProperty(nameof(filter))));
                ConfigTab.Add(new PropertyField(serializedObject.FindProperty(nameof(skinDistance))));
                ConfigTab.Add(new PropertyField(serializedObject.FindBackingField(nameof(maxPhysicsSteps))));
                ConfigTab.Add(new PropertyField(serializedObject.FindBackingField(nameof(Velocity))
                    .FindPropertyRelative(nameof(Velocity.allowBackwards))));

                Foldout AnglesFoldout = new()
                {
                    text = "Angle Thresholds",
                    value = false,
                };
                ConfigTab.Add(AnglesFoldout);
                SerializedProperty direction = serializedObject.FindBackingField(nameof(Direction));
                AnglesFoldout.Add(new PropertyField(direction.FindBackingFieldRelative(nameof(Direction.angleSlope)))
                { tooltip = "The minimum Angle from this Body's UP direction that is considered a slope rather than just a floor." });
                AnglesFoldout.Add(new PropertyField(direction.FindBackingFieldRelative(nameof(Direction.angleStandable)))
                { tooltip = "The maximum angle from this Body's UP direction that is considered standable." });
                AnglesFoldout.Add(new PropertyField(direction.FindBackingFieldRelative(nameof(Direction.angleWall)))
                { tooltip = "The minimum Angle from this Body's UP direction that is considered a wall rather than a slope." });
                AnglesFoldout.Add(new PropertyField(direction.FindBackingFieldRelative(nameof(Direction.angleInvertedSlope)))
                { tooltip = "The minimum Angle from this Body's UP direction that is considered an inverted slope rather than a wall." });
                AnglesFoldout.Add(new PropertyField(direction.FindBackingFieldRelative(nameof(Direction.angleCeiling)))
                { tooltip = "The minimum Angle from this Body's UP direction that is considered a ceiling." });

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
                    LVelocityLabel.text = $" F:{This.Velocity.f}, U:{This.Velocity.u}";
                    GVelocityLabel.text = $" X:{This.Velocity.x}, Y:{This.Velocity.y}";
                    DirectionLabel.text = This.Direction.Value.ToString("F2");
                    RotationLabel.text = This.Direction.Rotation.ToString();
                    GroundStateLabel.text = This.Anchor.ToString();
                    AnchorLabel.text = This.Anchor.AnchorPoint.Collider != null
                        ? $"{This.Anchor.AnchorPoint.normal.ToString("F2")}({This.Anchor.AnchorPoint.Collider.gameObject.name})"
                        : This.Anchor.AnchorPoint.normal.ToString("F2");
                }
                catch
                {
                    // swallow exceptions during assembly reloads / domain changes
                }
            }

        }
#endif
    }
}
