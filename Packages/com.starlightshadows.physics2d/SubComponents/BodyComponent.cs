using System;
using System.Collections.Generic;
using System.Text;
using SLS.EditorUtilities.ComponentHeaders;
using UnityEngine;
using UnityEngine.AI;

namespace SLS.Physics2D
{
    [System.Serializable, RequireComponent(typeof(MovementBody))]
    public abstract class BodyComponent : MonoBehaviour
    {
        #region Relations

        private void Reset() => HeaderItemAttribute.Reset(this);

        /// <summary>
        /// The owning PhysicsBody instance. This will be set by calling <see cref="Init"/>.
        /// </summary>
        [field: SerializeField, HeaderItem(true)] public MovementBody Body { get; private set; }

        public Rigidbody2D RB => Body.RB;

        public BodyAnchor Anchor => Body.Anchor;
        public BodyDirection Direction => Body.Direction;
        public BodyVelocity Velocity => Body.Velocity;
        public AnchorPoint AnchorPoint => Body.Anchor.AnchorPoint;
        public BodyDebug Debug => Body.Debug;
        public Vector2 Position
        {
            get => Body.Position;
            set => Body.Position = value;
        }
        public Collider2D Collider => Body.Collider;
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
