using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.SO.States
{
    /// <summary>
    /// Intermediate base for all concrete state assets (blank markers like <c>IdleStateSO</c> included).
    /// A plain <c>GenericStateSO</c> asset is data-only: it pairs with <c>GenericState</c> (see <c>UnitBase.CreateState</c>)
    /// and needs no dedicated behavior class.
    /// </summary>
    [CreateAssetMenu(fileName = "New GenericState", menuName = "SO/States/Generic", order = -10)]
    public class GenericStateSO : StateSO
    {
    }
}
