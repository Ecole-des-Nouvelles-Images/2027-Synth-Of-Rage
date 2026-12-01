using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.SO.States
{
    [CreateAssetMenu(fileName = "New BaseState", menuName = "SO/States/Base", order = 0)]
    public class BaseStateSO : StateSO
    {
        public BaseStateSO()
        {
            _isBlankState = true;
        }
    }
}
