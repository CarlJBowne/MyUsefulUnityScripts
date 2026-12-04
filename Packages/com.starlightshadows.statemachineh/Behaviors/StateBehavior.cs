using System;
using System.Collections;
using System.Collections.Generic;
using SLS.ObjectUtilities;
using SLS.StateMachineUltimate.Timelines;
using UnityEditor;
using UnityEngine;

namespace SLS.StateMachineUltimate
{

    /// <summary>  
    /// Behavior Scripts attached to a <see cref="StateMachineH.State"/>. Inherit from this to create functionality.  
    /// </summary>  
    [RequireComponent(typeof(State))]
    public abstract class StateBehavior : MonoBehaviour
    {
        /// <summary>  
        /// The <see cref="StateMachine"/> owning this behavior. Likely the most important field you'll be referencing a lot.  
        /// Override with the "new" keyword with an expression like "=> M as MyStateMachine" to get a custom <see cref="StateMachine"/>.  
        /// </summary>  
        public StateMachine Machine => State.Machine;

        /// <summary>  
        /// The current <see cref="StateMachineH.State"/>. Useful for referencing this SubObject.  
        /// </summary>  
        [field: SerializeField, HeaderComponent, Required] public State State { get; internal set; }

        /// <summary>  
        /// An indirection to access the <see cref="StateMachine"/>'s <see cref="GameObject"/> property.  
        /// </summary>  
        public new GameObject gameObject => Machine.gameObject;

        /// <summary>  
        /// An indirection to access the <see cref="StateMachine"/>'s <see cref="Transform"/> property.  
        /// </summary>  
        public new Transform transform => Machine.transform;

        /// <summary>  
        /// Sets up the <see cref="StateBehavior"/> and its serialized references with the specified <see cref="State"/> and marks it dirty if required.  
        /// </summary>  
        /// <param name="state">The <see cref="State"/> to associate with this behavior.</param>  
        /// <param name="makeDirty">Whether to mark the behavior as dirty in the editor.</param>  
        public void Setup(State @state, bool makeDirty = false)
        {
            this.State = @state;

            this.OnSetup();

#if UNITY_EDITOR
            if (makeDirty) EditorUtility.SetDirty(this);
#endif
        }

        /// <summary>  
        /// Called during the <see cref="StateMachine"/>'s setup process. Override to add custom setup logic. 
        /// </summary>  
        protected virtual void OnSetup()
        {
            if (State == null) State = GetComponent<State>();
        }

        /// <summary>  
        /// Happens when the <see cref="StateBehavior"/> is created/reset in the editor. Override to add custom reset logic. (Remember to call base.Reset())
        /// <br /> Resets the <see cref="StateBehavior"/> to its default state.  
        /// <br /> Ensures the <see cref="State"/> and <see cref="StateMachine"/> references are properly initialized.  
        /// </summary>  
        protected virtual void Reset() => OnSetup();

        /// <summary>  
        /// Called during the Awake phase of the <see cref="StateMachine"/>. Override to add custom logic.
        /// </summary>  
        protected virtual void OnAwake() { }
        internal void DoAwake() => OnAwake();

        /// <summary>  
        /// Called when this <see cref="StateBehavior"/>'s <see cref="State"/> is active during the <see cref="StateMachine"/>'s Update phase. Override to add custom logic. 
        /// </summary>  
        protected virtual void OnUpdate() { }
        internal void DoUpdate()
        {
            if (blockedForCycle) return;
            OnUpdate();
        }

        /// <summary>  
        /// Called when this <see cref="StateBehavior"/>'s <see cref="State"/> is active during the <see cref="StateMachine"/>'s FixedUpdate. Override to add custom logic.  
        /// </summary>  
        protected virtual void OnFixedUpdate() { }
        internal void DoFixedUpdate()
        {
            if (blockedForCycle) return;
            OnFixedUpdate();
        }

        /// <summary>  
        /// Called when entering this <see cref="StateBehavior"/>'s <see cref="State"/>. Override to add custom logic. 
        /// </summary>  
        /// <param name="prev">The previous <see cref="State"/> being left in this transition process.</param>  
        /// <param name="isFinal">Whether this is the end <see cref="State"/> being entered or if it has children.</param>
        protected virtual void OnEnter(State prev, bool isFinal) { }
        internal void DoEnter(State prev, bool isFinal)
        {
            if (blockedForCycle) return;
            OnEnter(prev, isFinal);
        }

        /// <summary>  
        /// Called when exiting this <see cref="StateBehavior"/>'s <see cref="State"/>. Override to add custom logic. 
        /// </summary>  
        /// <param name="next">The new <see cref="State"/> being entered in this transition process.</param>  
        protected virtual void OnExit(State next) { }
        internal void DoExit(State next)
        {
            if (blockedForCycle)
            {
                blockedForCycle = false;
                return;
            }
            OnExit(next);
        }

        /// <summary>  
        /// Retrieves a <see cref="Component"/> from the associated <see cref="StateMachine"/>.  
        /// </summary>  
        /// <typeparam name="C">The type of <see cref="Component"/> to retrieve.</typeparam>  
        /// <returns>The <see cref="Component"/> of type <typeparamref name="C"/>.</returns>  
        public C GetComponentFromMachine<C>() where C : Component => Machine.GetComponent<C>();

        /// <summary>  
        /// Attempts to retrieve a <see cref="Component"/> from the associated <see cref="StateMachine"/>.  
        /// </summary>  
        /// <typeparam name="C">The type of <see cref="Component"/> to retrieve.</typeparam>  
        /// <param name="result">The retrieved <see cref="Component"/>, if found.</param>  
        /// <returns>True if the <see cref="Component"/> was found; otherwise, false.</returns>  
        public bool TryGetComponentFromMachine<C>(out C result) where C : Component => Machine.TryGetComponent(out result);

        /// <summary>  
        /// Gets whether the <see cref="StateMachineH.State"> is currently active. 
        /// </summary>  
        public static implicit operator bool(StateBehavior B) => B != null && B.State.Active;

        /// <summary>
        /// Blocks this <see cref="StateBehavior"/> from doing anything for the duration of the <see cref="SLS.StateMachineUltimate.State"/>'s activation. <br/>
        /// Automatically undone when the State is exited.<br/>
        /// Can be undone with <see cref="UnBlockForThisCycle"/>
        /// </summary>
        public void BlockForThisCycle()
        {
            blockedForCycle = true;
        }

        /// <summary>
        /// Undoes the effects of <see cref="BlockForThisCycle"/>, re-enabling functionality. <br/>
        /// If run while the current <see cref="SLS.StateMachineUltimate.State"/> is active, will cause OnEnter like functionality unless manually disabled. <br/>
        /// Be very intentional with how you use this.
        /// </summary>
        public void UnBlockForThisCycle(bool doEnterLogic = true)
        {
            blockedForCycle = false;
            if (State.Active && doEnterLogic)
                OnEnter(null, Machine.CurrentState == State);
        }
        private bool blockedForCycle;

        public void AssertMachineComponent<T>(ref T slot) where T : Component
        {
            if (slot != null) return;
            if (TryGetComponentFromMachine(out slot)) return;
            this.GetExecutionDetails(out _, out bool playing, out _);
            if (playing) DestroyImmediate(this);
            else
            {
                slot = State.Machine.origin.AddComponent<T>();
#if UNITY_EDITOR
                UnityEditor.EditorUtility.SetDirty(State.Machine.origin);
#endif
            }
        }
    }

    [RequireComponent(typeof(State))]
    public abstract class StateBehavior<T> : StateBehavior where T : Component
    {
        [SerializeField, HeaderComponent, Required] protected T CoreComp;

        protected override void OnSetup()
        {
            if (State == null) State = GetComponent<State>();
            AssertMachineComponent(ref CoreComp);
        }
    }
    [RequireComponent(typeof(State))]
    public abstract class StateBehavior<T, Y> : StateBehavior where T : Component where Y : Component
    {
        [SerializeField, HeaderComponent, Required] protected T CoreComp1;
        [SerializeField, HeaderComponent, Required] protected Y CoreComp2;

        protected override void OnSetup()
        {
            if (State == null) State = GetComponent<State>();
            AssertMachineComponent(ref CoreComp1);
            AssertMachineComponent(ref CoreComp2);
        }
    }
    [RequireComponent(typeof(State))]
    public abstract class StateBehavior<T, Y, U> : StateBehavior where T : Component where Y : Component where U : Component
    {
        [SerializeField, HeaderComponent, Required] protected T CoreComp1;
        [SerializeField, HeaderComponent, Required] protected Y CoreComp2;
        [SerializeField, HeaderComponent, Required] protected U CoreComp3;

        protected override void OnSetup()
        {
            if (State == null) State = GetComponent<State>();
            AssertMachineComponent(ref CoreComp1);
            AssertMachineComponent(ref CoreComp2);
            AssertMachineComponent(ref CoreComp3);
        }
    }
}