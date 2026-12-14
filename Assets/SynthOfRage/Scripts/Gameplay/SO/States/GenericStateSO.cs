using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.SO.States
{
    /// <summary>
    /// Intermediate base for all concrete state assets (blank markers like <c>IdleStateSO</c> included).
    /// A plain <c>GenericStateSO</c> asset has no dedicated behavior class: units that receive one map it
    /// to <c>null</c> in <c>UnitBase.CreateState</c> (<see cref="SynthOfRage.Scripts.Gameplay.Common.StateMachine.FSM.Init">FSM.Init</see> logs an error and skips the entry).
    /// </summary>
    [CreateAssetMenu(fileName = "New GenericState", menuName = "SO/States/Generic", order = -10)]
    public class GenericStateSO : StateSO
    {
    }
}
