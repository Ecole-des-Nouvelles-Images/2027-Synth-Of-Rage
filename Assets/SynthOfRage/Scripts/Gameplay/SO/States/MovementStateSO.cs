using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.SO.States
{
    [CreateAssetMenu(fileName = "New MovementState", menuName = "SO/States/Movement", order = 0)]
    public class MovementStateSO : StateSO
    {
        /// <summary>
        /// One value to define for movements
        ///=> move speed, jump power
        /// </summary>
        public float MainValue;
    }
}