using System;
using System.Collections.Generic;
using UnityEngine;

using SynthOfRage.Scripts.Gameplay.Common.InputCommands;
using SynthOfRage.Scripts.Gameplay.Interfaces;
using SynthOfRage.Scripts.Gameplay.Common.StateMachine;
using SynthOfRage.Scripts.Gameplay.SO.States;
using SynthOfRage.Scripts.Gameplay.Unit.Player;
using SynthOfRage.Scripts.Utilities.Attributes;

namespace SynthOfRage.Scripts.Gameplay.Unit
{
    /// <summary>
    /// Base class for all units (or "entities") from player to enemies.<br/>
    /// Contains all data and logic shared between units.
    /// </summary>
    [RequireComponent(typeof(FSM))]
    [RequireComponent(typeof(Animator))]
    public abstract class UnitBase : MonoBehaviour, IDamageable
    {
        #region Events

        public Action<float> OnHurt;

        #endregion

        /// <summary>Lifetime of a buffered input command, in <b>fixed frames</b> (60 per second at the project's fixed timestep). <b>Negative = infinite</b> (never expires). Mostly important for the <see cref="Player.Avatar">Avatar</see></summary>
        [Header("Internals")]
        [Tooltip("How many fixed frames a buffered command stays alive before the buffer resets — the input anticipation window. Negative = infinite (never expires), e.g. for AI units that anticipate early.")]
        [DisplayAs("({0:0.##} seconds at 60 fixed fps)", ValueScale = 1f / 60f)]
        [SerializeField] private int _bufferLifetimeFrames = 30; // 0.5 s at 60 fixed fps

        [Header("State data")]
        [Tooltip("Every state this unit can enter, with its data asset. Command marks the states directly triggerable by a command; None = reachable only via routing.")]
        [SerializeField] private List<StateEntry> _stateEntries = new();
        
        [Header("Gameplay")]
        [SerializeField] private int _maxHP;

        public InputBuffer InputBuffer { get; private set; } = new();
        public FSM FSM { get; protected set; }

        /// <summary>
        /// Entity-specific vertical velocity shared by its States across transitions.
        /// Global gravity parameters and calculations are centralized in SimPhysics.
        /// </summary>
        public float VerticalVelocity { get; set; }
        public Animator Animator { get; private set; }
        public IReadOnlyList<StateEntry> StateEntries => _stateEntries;
        public int MaxHP => _maxHP;
        public int HP { get; private set; }
        public int HPRatio => HP / MaxHP;
        public AvatarHurtbox AvatarHurtbox;

        protected virtual void Awake()
        {
            if (transform.childCount >= 2) AvatarHurtbox = transform.GetChild(0)?.GetComponent<AvatarHurtbox>();
            else UnityEngine.Debug.LogError($"{name} has not 2 children where first with {nameof(AvatarHurtbox)}");
            InputBuffer = new InputBuffer(_bufferLifetimeFrames);
            Animator = GetComponent<Animator>();
        }

        protected virtual void Start()
        {
            FSM = GetComponent<FSM>();
        }
        /// <summary>
        /// Pair a state's data asset with the runtime behavior class this unit uses for it, called once per
        /// state entry by <see cref="FSM.Init"/>. Abstract on purpose: every unit must map its SO types
        /// explicitly — e.g. the Avatar maps <c>MoveStateSO → AvatarStateMove</c>. Return <c>null</c> for an
        /// unsupported asset (<see cref="FSM.Init"/> logs an error and skips the entry).
        /// The asset itself stays the immutable, shared data template.
        /// </summary>
        public abstract BaseState CreateState(StateSO data, FSM fsm);

        /// <summary>
        /// Runs once after the active FSM state has completed its FixedUpdate work.
        /// Units can use this for shared physics processing that must not depend on state.
        /// </summary>
        public virtual void OnPostFixedUpdate()
        {
        }

        /// <summary>
        /// Whether this unit supports combo grace: chain inputs stay accepted for a few frames
        /// (<see cref="Common.Data.ComboTable.GraceFrames"/>) after a chainable state completed naturally, while the
        /// FSM sits in its default state (see <see cref="FSM.TryGraceChain"/>). Off by default — players opt in.
        /// </summary>
        public virtual bool ComboGraceEnabled => false;

        /// <summary>
        /// Resolve an incoming command to the target state for this frame. The default implementation is
        /// <see cref="ResolveCommand"/>; override only for unit-specific needs.
        /// </summary>
        public virtual BaseState ProcessCommand(InputCommand command) => ResolveCommand(command);

        /// <summary>
        /// Generic command resolution chain, shared by all units and evaluated in this order:
        /// <list type="number">
        /// <item><term>Empty command → see <see cref="FSM.DefaultState">FSM.DefaultState</see></term></item>
        /// <item><term>Current state chaining combo → the command match something in the current combo chain. Resolved via <see cref="BaseState.TryChain"/>.</term></item>
        /// <item><term>Combo grace → within the grace window of the last completed chainable state (usually while in the default state), the command resolves through that state's chain table. Resolved via <see cref="FSM.TryGraceChain"/>; only when <see cref="ComboGraceEnabled"/>.</term></item>
        /// <item><term>Routing command/state → the command have multiple outputs via <see cref="InputCommand.OutputStateID"/> and the command-mapped state's asset is <see cref="Common.Data.IRoutable"/>; resolved via <see cref="BaseState.ResolveOutput"/>.</term></item>
        /// <item><term>The command is directly mapped to a state (example: <see cref="ECommandType.Move"/> → <see cref="SynthOfRage.Scripts.Gameplay.Unit.Player.States.AvatarStateMove">AvatarStateMove</see>).</term></item>
        /// </list>
        /// </summary>
        /// <remarks>No allocation / O(1) complexity</remarks>
        protected BaseState ResolveCommand(InputCommand command)
        {
            if (command.IsEmpty)
                return FSM.DefaultState;

            if (FSM.CurrentState != null && FSM.CurrentState.TryChain(command, out BaseState chained))
            {
                // TODO: Add hit condition for chaining combos (for attacks ?)
                return chained;
            }

            // Combo grace: still checked before routing and the direct map, so a chain-matching input continues
            // the combo instead of restarting it from the base attack.
            if (FSM.TryGraceChain(command, out BaseState graceChained))
                return graceChained;

            // Payload routing is data-driven: any command-mapped state whose asset carries a route table
            // (IRoutable) resolves the OutputStateID through BaseState.ResolveOutput — no marker interface needed,
            // so the concrete behavior class chosen by CreateState never interferes with routing.
            if (command.HasMultipleOutputs
                && FSM.States.TryGet(command.Type, out BaseState mapped)
                && mapped.StateData is Common.Data.IRoutable { Route: not null })
            {
                return mapped.ResolveOutput(command.OutputStateID);
            }

            return FSM.States.TryGet(command.Type, out BaseState direct) ? direct : FSM.DefaultState;
        }

        public virtual void Hit(int amount)
        {
            HP = Mathf.Clamp(HP - Mathf.Abs(amount), 0, MaxHP);
            OnHurt.Invoke(HPRatio);
        }
    }
}