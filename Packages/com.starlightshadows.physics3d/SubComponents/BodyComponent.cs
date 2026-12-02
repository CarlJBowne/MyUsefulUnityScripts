using System;
using System.Collections.Generic;
using System.Text;
using SLS.EditorUtilities.ComponentHeaders;
using UnityEngine;
using UnityEngine.AI;

namespace SLS.Physics3D
{
    [System.Serializable, RequireComponent(typeof(MovementBody))]
    public abstract class BodyComponent : MonoBehaviour
    {
        #region Relations
        /// <summary>
        /// The owning PhysicsBody instance. This will be set by calling <see cref="Init"/>.
        /// </summary>
        [field: SerializeField, HeaderItem(true)] public MovementBody Body { get; private set; }

        private void Reset() => HeaderItemAttribute.Reset(this);
        public Rigidbody RB => Body.RB;

        public BodyAnchor Anchor => Body.Anchor;
        public BodyDirection Direction => Body.Direction;
        public BodyVelocity Velocity => Body.Velocity;
        public AnchorPoint AnchorPoint => Body.Anchor.AnchorPoint;
        public BodyDebug Debug => Body.Debug;
        public NavMeshAgent NavAgent => Body.NavAgent;
        public Vector3 Position
        {
            get => Body.Position;
            set => Body.Position = value;
        }
        public Collider Collider => Body.Collider;
        #endregion

        protected void Print(Func<string> value)
        {
#if UNITY_EDITOR
            if (!Body.Debug.DisplayDebugString) return;
            Body.Debug.AppendLine(value?.Invoke());
#endif
        }
    }
}
