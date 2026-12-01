using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.SO.States
{
    [CreateAssetMenu(fileName = "New MovementState", menuName = "SO/States/Movement", order = 10)]
    public class MovementStateSO : StateSO
    {
        /// <summary>The value that defines movements (ex: move speed, jump power, etc...)</summary>
        [Header("Properties")]
        public float MainValue;
    }
}
