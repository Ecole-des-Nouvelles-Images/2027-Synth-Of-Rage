using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.SO.States
{
    /// <summary>
    /// Marker asset for the Idle state: pairs with the unit's idle behavior class via <c>UnitBase.CreateState</c>.
    /// Open-ended by default (no phases = never auto-ends): Idle is the FSM's default state and only leaves on a command.
    /// </summary>
    [CreateAssetMenu(fileName = "New IdleState", menuName = "SO/States/Idle", order = -9)]
    public class IdleStateSO : GenericStateSO
    {
    }
}
