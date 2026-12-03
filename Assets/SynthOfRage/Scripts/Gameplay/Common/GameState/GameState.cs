using SynthOfRage.Scripts.Gameplay.Managers;

namespace SynthOfRage.Scripts.Gameplay.Common.GameState
{
    public abstract class GameState
    {
        public abstract void Start();
        public abstract void Update();
        public abstract void Exit();
    }
}