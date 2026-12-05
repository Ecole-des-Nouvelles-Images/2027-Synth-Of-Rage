using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.SO.States
{
    /// <summary>
    /// Marker asset for the Special state: pairs with the unit's special behavior class via <c>UnitBase.CreateState</c>.
    /// </summary>
    [CreateAssetMenu(fileName = "New SpecialState", menuName = "SO/States/Special", order = -7)]
    public class SpecialStateSO : GenericStateSO
    {
    }
}
