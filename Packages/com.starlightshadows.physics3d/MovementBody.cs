using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using SLS.ObjectUtilities;
using UnityEngine;
using UnityEngine.AI;
using System.Linq;

#if UNITY_EDITOR
#endif

namespace SLS.Physics3D
{
    /// <summary>
    /// Core Moving Body component that owns per-entity physics state and delegates movement
    /// resolution to modular <see cref="PhysicsResolver"/> implementations. <br/>
    /// This component centralizes the Rigidbody/Collider/NavMeshAgent integration, exposes
    /// the high-level physical concepts (velocity, ground state, facing direction), and
    /// coordinates resolver selection and invocation each FixedUpdate.
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(Collider), typeof(NavMeshAgent))]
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

            RB.linearVelocity = Vector3.zero;
            RB.angularVelocity = Vector3.zero;

            Resolver?.FixedUpdateFormer();

            if (Direction.lookTarget != null && Velocity.lookVelocity > 0f)
                Direction.Set(Direction.lookTarget.position - Position, Velocity.lookVelocity * Time.fixedDeltaTime);
            else if (Velocity.r != 0f) Direction.RotationY += Velocity.r * Time.fixedDeltaTime;

            Vector3 stepZeroVelocity = Velocity.Global * Time.fixedDeltaTime;

            Step = 0;
            if (stepZeroVelocity.IsNan() || stepZeroVelocity.sqrMagnitude > 300)
                stepZeroVelocity = Vector3.zero;

            Resolver?.Move(stepZeroVelocity);

            Resolver?.FixedUpdateLatter();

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

        [Tooltip("The maximum amount of steps this resolver allows.")]
        [SerializeField] public int maxPhysicsSteps = 6;
        /// <summary>
        /// The buffer (in world units) used when performing a downwards sweep to
        /// determine whether the body is grounded. Small positive values help
        /// tolerate minor geometry gaps and numerical jitter.
        /// </summary>
        [field: SerializeField] public float defaultCheckBuffer { get; private set; } = 0.1f;

        #region Resolvers

        public PhysicsResolver Resolver => resolver;
        private PhysicsResolver resolver = null;
        public void SelectGroundResolver() => SelectResolver(groundResolver);
        public void SelectAirResolver() => SelectResolver(airResolver);
        public void SelectResolver(bool airborne) => SelectResolver(airborne ? airResolver : groundResolver);
        public void SelectResolver(PhysicsResolver newResolver)
        {
            if (newResolver == Resolver || newResolver == null) return;

            PhysicsResolver prev = Resolver;
            newResolver.TryEnter(ref resolver);
            if (prev == resolver) return;
            prev?.OnExit();
        }

        /// <summary>
        /// The amount of MoveSteps this <see cref="MovementBody"/> has gone through in this FixedUpdate sharedacross / all of its <see cref="PhysicsResolver"/>s
        /// </summary>
        public int Step { get; internal set; } = 0;

        #endregion

        #region Sweeps

        /// <summary>
        /// Performs a sweep test using the internal Rigidbody to determine whether this
        /// body would collide when translated by <paramref name="offset"/>. Optionally
        /// supports a temporary origin and a buffer distance to shrink the effective start
        /// location for the sweep.
        /// </summary>
        /// <param name="offset">The desired translation vector to sweep along.</param>
        /// <param name="hit">Outputs the first RaycastHit detected by the sweep (if any).</param>
        /// <param name="buffer">A small buffer to back the test origin up along <paramref name="offset"/>. Defaults to 0.</param>
        /// <param name="tempOrigin">An optional temporary origin to perform the sweep from instead of the current RB position.</param>
        /// <param name="queryTriggerInteraction">Whether the sweep should hit trigger colliders. Defaults to Ignore.</param>
        /// <returns>True if the sweep detected a collider, otherwise false.</returns>
        public PhysicsSweep Sweep(Vector3 offset, bool relative = false, float? buffer = null, Vector3? tempOrigin = null, QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.Ignore)
        {
            buffer ??= defaultCheckBuffer;
            Vector3 originalPos = RB.position;
            if (relative) offset = transform.TransformVector(offset);

            if (tempOrigin.HasValue && buffer > 0) RB.MovePosition(tempOrigin.Value - (offset.normalized * buffer.Value));
            else if (tempOrigin.HasValue) RB.MovePosition(tempOrigin.Value);
            else if (buffer > 0) RB.MovePosition(RB.position - (offset.normalized * buffer.Value));

            bool didHit = RB.SweepTest(offset.normalized, out RaycastHit hit, offset.magnitude + buffer ?? defaultCheckBuffer, queryTriggerInteraction);

            if (tempOrigin.HasValue || buffer > 0) RB.MovePosition(originalPos);

            hit.distance = (hit.distance - buffer.Value).Min(0);

            PhysicsSweep result = new()
            {
                hit = didHit,
                distance = hit.distance,
                input = offset,
                leftover = offset - (offset.normalized * hit.distance),
                normal = !relative ? hit.normal : transform.InverseTransformVector(hit.normal),
                isRelative = relative,
                anchorPoint = new AnchorPoint(hit),
                angle = Direction.Angle(hit.normal),
                barycentricCoordinate = hit.barycentricCoordinate
            };

#if UNITY_EDITOR
            if (Debug.DisplaySweeps)
            {
                var display = new BodyDebug.SweepTestDisplay()
                {
                    origin = !tempOrigin.HasValue ? Center : tempOrigin.Value + Offset,
                    direction = offset,
                    hit = result,
                    hitDistance = hit.distance,
                    hitNormal = hit.normal
                };
                Debug.Add(display);
            }
#endif

            return result;
        }

        public bool Sweep(Vector3 offset, out PhysicsSweep result, bool relative = false, float? buffer = null, Vector3? tempOrigin = null, QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.Ignore)
        {
            result = Sweep(offset, relative, buffer, tempOrigin, queryTriggerInteraction);
            return result.hit;
        }

        #endregion

        #region LifeCycle and Components

        [field: SerializeField, HeaderComponent, Required, HideComponent(true), InlineComponent] 
        public Rigidbody RB { get; internal set; }
        [field: SerializeField, HeaderComponent, Required, HideComponent(true), InlineComponent] 
        public Collider Collider { get; internal set; }
        [field: SerializeField, HeaderComponent, HideComponent(true), InlineComponent] 
        public NavMeshAgent NavAgent { get; internal set; }

        /// <summary>
        /// The current velocity container for this body. Contains both local (f/s/u) and
        /// global (x/y/z) representations and helper methods to keep them in sync.
        /// </summary>
        [field: SerializeField, HeaderComponent, Required, HideComponent] public BodyVelocity Velocity { get; internal set; }
        /// <summary>
        /// Current <see cref="BodyAnchor"/> for this body. Tracks whether the body is grounded, the
        /// anchor point (surface normal/point/collider) and exposes checks for ledges and
        /// slope limits.
        /// </summary>
        [field: SerializeField, HeaderComponent, Required, HideComponent] public BodyAnchor Anchor { get; internal set; } = new();
        /// <summary>
        /// Direction helper that represents the local forward vector used for local
        /// velocity computations and rotation helpers.
        /// </summary>
        [field: SerializeField, HeaderComponent, Required, HideComponent] public BodyDirection Direction { get; internal set; }
        /// <summary>
        /// Debug Data container for this body. Used to store and display useful debug information
        /// </summary>
        [field: SerializeField, HeaderComponent, HideComponent(true), InlineComponent(true)] public BodyDebug Debug { get; internal set; } = new();


        /// <summary>
        /// Unity Reset callback used to initialize related components when the component
        /// is first added or when Reset is invoked in the editor.
        /// </summary>
        protected virtual void Reset()
        {
            this.ResetComponents();
            Velocity.Body = this;
            Direction.Body = this;
            Anchor.Body = this;
        }

        /// <summary>
        /// Unity Awake lifecycle event. Ensures required components exist, initializes
        /// subcomponents and resolves any initial ground snap.
        /// </summary>
        protected virtual void Awake()
        {
            if (RB == null) RB = GetComponent<Rigidbody>();
            if (Collider == null) Collider = GetComponent<Collider>();
            if (NavAgent == null) NavAgent = GetComponent<NavMeshAgent>();

            if (NavAgent != null)
            {
                NavAgent.updateRotation = false;
                NavAgent.enabled = false;
            }

            if (resolvers.Count == 0) resolvers = gameObject.GetComponents<PhysicsResolver>().ToList();
            for (int i = 0; i < resolvers.Count; i++) if (resolvers[i]) resolvers[i].OnStart();

            if (groundResolver && groundResolver.TryEnter(ref resolver)) { }
            else if (airResolver && airResolver.TryEnter(ref resolver)) { }
            else if (resolvers.Count > 0 && resolvers[0] && resolvers[0].TryEnter(ref resolver)) { }
            else
            {
                resolver = null;
                enabled = false;
            }
        }

        void OnEnable()
        {
            RB.isKinematic = false;
            RB.detectCollisions = true;
            RB.useGravity = false;
            Collider.enabled = true;
            SelectGroundResolver();
        }
        void OnDisable()
        {
            RB.isKinematic = true;
            RB.detectCollisions = false;
            RB.useGravity = false;
            Collider.enabled = false;
            NavAgent.enabled = false;
            SelectResolver(null);
        }

        public void Enable(Vector3? atPosition, Vector3? withDirection)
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
        public Vector3 Position
        {
            get => enabled
                ? Resolver is not NavMeshPhysResolver
                    ? RB.position
                    : NavAgent.nextPosition
                : transform.position;
            set
            {
                if (enabled)
                {
                    if (NavAgent.enabled) NavAgent.Warp(value);
                    else RB.MovePosition(value);
                }
                else
                {
                    transform.position = value;
                    RB.position = value;
                    RB.MovePosition(value);
                }

            }
        }

        /// <summary>
        /// The center of the collider for this body.
        /// </summary>
        public Vector3 Center => Position +
            (Collider is CapsuleCollider cap ? cap.center
            : Collider is BoxCollider box ? box.center
            : Collider is SphereCollider sph ? sph.center
            : Vector3.zero
            );
        public Vector3 Offset =>
            Collider is CapsuleCollider cap ? cap.center
            : Collider is BoxCollider box ? box.center
            : Collider is SphereCollider sph ? sph.center
            : Vector3.zero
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
        protected virtual void OnCollisionEnter(Collision collision)
        {
            ContactPoint contact = collision.GetContact(0);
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
        /// <param name="objectChange">True if the collider surface changed since last ground.</param>
        public virtual void OnAnchor(bool wasntGrounded, bool objectChange) => SelectGroundResolver();

        /// <summary>
        /// Called by <see cref="BodyAnchor"/> when this body leaves the ground. Override
        /// to perform game-specific airborne entry behavior. The default implementation
        /// will re-evaluate the active resolver.
        /// </summary>
        /// <param name="newValue">The new ground state value being transitioned to.</param>
        public virtual void OnDeanchor() => SelectGroundResolver();

        public virtual void WalkOff() => Anchor.DeAnchor();

        protected bool cancelResolverContinuance = false;
        public bool CancelResolverContinuance(bool set = false)
        {
            if (set) cancelResolverContinuance = true;
            return cancelResolverContinuance;
        }

        public virtual void CollisionOverride(ref PhysicsSweep payload)
        {for (int i = 0; i < collisionOverrides.Count; i++) collisionOverrides[i].CollisionOverride(ref payload);}

        public List<ICollisionOverride> collisionOverrides { get; private set; } = new();

        #endregion

        public static bool DISABLE_PHYSICS_BODIES = false;

#if UNITY_EDITOR
        private void OnDrawGizmos() => Debug?.DisplayGizmos();
#endif
    }
}
