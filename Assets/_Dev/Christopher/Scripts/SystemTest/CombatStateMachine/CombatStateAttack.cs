using UnityEngine;
using Avatar = _Old.Gameplay.Unit.Player.Avatar;

namespace _Dev.Christopher.Scripts.SystemTest.CombatStateMachine
{
    public class CombatStateAttack : CombatState
    {
        private float _timerSim;

        public CombatStateAttack(FsmCombat fsmCombat, Avatar avatar) : base(fsmCombat, avatar)
        {
            FSMCombat = fsmCombat;
            Avatar = avatar;
        }

        public override void OnStart()
        {
            Debug.Log("AttackState");
            _timerSim = 2f;
        }

        public override void OnUpdate()
        {
            if (_timerSim > 0)
            {
                _timerSim -= Time.deltaTime;
            }
            else
            {
                FSMCombat.ChangeState(FSMCombat.OtherState);
            }
        }

        public override void OnEnd()
        {
            throw new System.NotImplementedException();
        }
    }
}
