using _Old.Gameplay.Unit.Foes;
using SynthOfRage.Scripts.Gameplay.Interfaces;
using UnityEngine;

namespace _Old.Gameplay.Unit
{
    /// <summary>
    /// Represent the foundation for all behavioral units in the game, including the Player and its enemies.<br/>
    /// <seealso cref="Avatar"/>
    /// <seealso cref="Foe"/>
    /// </summary>
    public abstract class UnitBase : MonoBehaviour
    {
        public void TakeDamage(int damage)
        {
            throw new System.NotImplementedException();
        }
    }
}