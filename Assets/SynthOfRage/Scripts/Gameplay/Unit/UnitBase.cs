using System;
using System.Collections.Generic;
using UnityEngine;

using SynthOfRage.Scripts.Gameplay.Common.InputCommands;
using SynthOfRage.Scripts.Gameplay.Interfaces;
using SynthOfRage.Scripts.Gameplay.Common.StateMachine;
using SynthOfRage.Scripts.Gameplay.Common.StateMachine.States;
using SynthOfRage.Scripts.Gameplay.SO.States;

namespace SynthOfRage.Scripts.Gameplay.Unit
{
    /// <summary>
    /// Base class for all units (or "entities") from player to enemies.<br/>
    /// Contains all data and logic shared between units.
    /// </summary>
    [RequireComponent(typeof(FSM))]
    public abstract class UnitBase : MonoBehaviour, IDamageable
    {
        #region Events

        public Action<float> OnHurt;

        #endregion

        /// <summary>The delay before the command buffer reset. Mostly important for the <see cref="Player.Avatar">Avatar</see></summary>
        [Header("Internals")]
        [SerializeField] private float _bufferResetDelay = 1.5f;

        public InputBuffer InputBuffer { get; private set; }
        public FSM FSM { get; protected set; }

        /// <summary>
        /// Serializable entry mapping one state of this unit: its data asset, and the command that triggers it
        /// directly. <see cref="ECommandType.None"/> = not command-triggered: the state is still registered (and
        /// gets its data), but can only be reached through routing (combo chains, routed payloads).
        /// </summary>
        [Serializable]
        public class StateEntry
        {
            public StateSO Data;
            public ECommandType Command = ECommandType.None;
        }

        [Header("State data")]
        [Tooltip("Every state this unit can enter, with its data asset. Command marks the states directly triggerable by a command; None = reachable only via routing.")]
        [SerializeField] private List<StateEntry> _stateEntries = new();
        public IReadOnlyList<StateEntry> StateEntries => _stateEntries;

        /// <summary>
        /// Pair a state's data asset with the runtime behavior class this unit uses for it, called once per
        /// state entry by <see cref="FSM.Init"/>. Abstract on purpose: every unit must map its SO types
        /// explicitly — e.g. the Avatar maps <c>MoveStateSO → AvatarStateMove</c>. Return <c>null</c> for an
        /// unsupported asset (<see cref="FSM.Init"/> logs an error and skips the entry).
        /// The asset itself stays the immutable, shared data template.
        /// </summary>
        public abstract BaseState CreateState(StateSO data, FSM fsm);

        [Header("Gameplay")]
        [SerializeField] private int _maxHP;

        public int MaxHP => _maxHP;
        public int HP { get; private set; }
        public int HPRatio => HP / MaxHP;

        protected virtual void Awake()
        {
            InputBuffer = new InputBuffer(_bufferResetDelay);
        }

        protected virtual void Start()
        {
            FSM = GetComponent<FSM>();
        }

        protected virtual void Update()
        {
            InputBuffer.ManageLifecycle();
        }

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
        /// <item><term>Routing command/state → the command have multiple outputs via <see cref="InputCommand.OutputStateID"/> and is consumed by a <see cref="IRoutedState"/>.</term></item>
        /// <item><term>The command is directly mapped to a state (example: <see cref="ECommandType.Move"/> → <see cref="SynthOfRage.Scripts.Gameplay.Unit.Player.States.AvatarStateMove">AvatarStateMove</see>).</term></item>
        /// </list>
        /// </summary>
        /// <remarks>No allocation / O(1) complexity</remarks>
        protected BaseState ResolveCommand(InputCommand command)
        {
            if (command.IsEmpty)
                return FSM.DefaultState;

            if (FSM.CurrentState != null && FSM.CurrentState.TryChain(command, out BaseState chained))
                return chained;

            if (command.HasMultipleOutputs
                && FSM.States.TryGet(command.Type, out BaseState mapped)
                && mapped is IRoutedState routed)
            {
                return routed.ResolveOutput(command.OutputStateID);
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
