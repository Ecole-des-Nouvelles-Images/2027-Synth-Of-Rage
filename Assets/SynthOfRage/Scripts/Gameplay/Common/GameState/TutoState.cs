using SynthOfRage.Scripts.Gameplay.Managers;

namespace SynthOfRage.Scripts.Gameplay.Common.GameState
{
    public class TutoState : GameState
    {
        public override void Start()
        {
            SetupTuto();
        }

        public override void Update()
        {
            throw new System.NotImplementedException();
        }

        public override void Exit()
        {
            throw new System.NotImplementedException();
        }
        private void SetupTuto(){}
    }
}