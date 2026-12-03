using SynthOfRage.Scripts.Gameplay.Managers;

namespace SynthOfRage.Scripts.Gameplay.Common.GameState
{
    public class TitleScreenState : GameState
    {
        public override void Start()
        {
            SetupTitle();
        }

        public override void Update()
        {
            throw new System.NotImplementedException();
        }

        public override void Exit()
        {
            throw new System.NotImplementedException();
        }
        private void SetupTitle(){}
    }
}