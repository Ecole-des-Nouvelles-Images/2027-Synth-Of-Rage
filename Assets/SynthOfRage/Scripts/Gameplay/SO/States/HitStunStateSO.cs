using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.SO.States
{
    /// <summary>
    /// Marker asset for the HitStun state: pairs with the unit's hit-stun behavior class via <c>UnitBase.CreateState</c>.
    /// Reached through <c>FSM.ForceState</c> (external interrupt, e.g. a collider signal), not through a command:
    /// keep it blank, open-ended and non-cancellable so the FSM machinery halts until the state ends.
    /// </summary>
    [CreateAssetMenu(fileName = "New HitStunState", menuName = "SO/States/HitStun", order = -8)]
    public class HitStunStateSO : GenericStateSO
    {
    }
}
