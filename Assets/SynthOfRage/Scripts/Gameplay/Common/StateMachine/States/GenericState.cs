using SynthOfRage.Scripts.Gameplay.SO.States;
using UnityEngine.Scripting;

namespace SynthOfRage.Scripts.Gameplay.Common.StateMachine.States
{
    /// <summary>
    /// Default runtime state, used when the owning unit's factory (<see cref="SynthOfRage.Scripts.Gameplay.Unit.UnitBase.CreateState">UnitBase.CreateState</see>)
    /// has no specific pairing for the <see cref="StateSO"/> asset. Behavior is purely data-driven
    /// (phases, duration and cancellability come from the SO asset).
    /// </summary>
    [Preserve]
    public class GenericState : BaseState
    {
        public GenericState(FSM context) : base(context) { }
    }
}
