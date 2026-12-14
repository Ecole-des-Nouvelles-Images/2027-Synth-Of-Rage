using _Old.Gameplay.Unit.Player;

namespace _Dev.Christopher.Scripts.SystemTest.CombatStateMachine
{
    public abstract class CombatState
    {
        protected FsmCombat FSMCombat;
        protected Avatar Avatar;

        protected CombatState(FsmCombat fsmCombat, Avatar avatar)
        {
            FSMCombat = fsmCombat;
            Avatar = avatar;
        }

        public abstract void OnStart();
        public abstract void OnUpdate();
        public abstract void OnEnd();
    }
}
