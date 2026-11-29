using System;
using System.Collections.Generic;
using UnityEngine;

using SynthOfRage.Scripts.Gameplay.Common.InputCommands;
using SynthOfRage.Scripts.Gameplay.Common.StateMachine;
using SynthOfRage.Scripts.Gameplay.Unit.Player.States;

namespace SynthOfRage.Scripts.Gameplay.Unit.Player
{
    /// <summary>
    /// The main class that represents the player.
    /// Act as a hub or context for all other required components and gameplay logic
    /// </summary>
    [RequireComponent(typeof(AvatarController))]
    public class Avatar : UnitBase
    {
        protected override void Awake()
        {
            base.Awake();
        }

        protected override void Start()
        {
            base.Start();

            if (FSM == null)
                throw new Exception("FSM is not recovered by Avatar");

            FSM.Init(this, new List<(ECommandType, BaseState)>
            {
                (ECommandType.Idle, new AvatarStateIdle(FSM)),
                (ECommandType.Move, new AvatarStateMove(FSM)),
                (ECommandType.Jump, new AvatarStateJump(FSM)),
                (ECommandType.Dash, new AvatarStateDash(FSM)),
                (ECommandType.LightAttack, new AvatarStateLightAttackRoot(FSM)),
                (ECommandType.HeavyAttack, new AvatarStateHeavyAttackRoot(FSM)),
                (ECommandType.Special, new AvatarStateSpecial(FSM)),
            });
        }

        protected override void Update()
        {
            base.Update();
        }

        public override BaseState ProcessCommand(InputCommand command)
        {
            return command.IsEmpty ? FSM.DefaultState : FSM.States.GetByKey(command.Type);
        }
    }
}
