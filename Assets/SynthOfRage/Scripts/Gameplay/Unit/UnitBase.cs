using SynthOfRage.Scripts.Gameplay.Common.InputCommands;
using SynthOfRage.Scripts.Gameplay.Common.StateMachine;
using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.Unit
{
    /// <summary>
    /// Base class for all units (or "entities") from player to enemies.<br/>
    /// Contains all data and logic shared between units.
    /// </summary>
    [RequireComponent(typeof(FSM))]
    public abstract class UnitBase : MonoBehaviour
    {
        /// <summary>The delay before the command buffer reset.<br/>Mostly important for the <see cref="Player.Avatar">Avatar</see></summary>
        [SerializeField] private float _bufferResetDelay = 1.5f;

        public InputBuffer InputBuffer { get; private set; }
        public FSM FSM { get; protected set; }

        protected virtual void Awake()
        {
            InputBuffer = new InputBuffer(_bufferResetDelay);
        }

        protected virtual void Start()
        {
            FSM = GetComponent<FSM>();
        }

        protected virtual void Update()
        {
            InputBuffer.ManageLifecycle();
        }

        public abstract BaseState ProcessCommand(InputCommand command);
    }
}
