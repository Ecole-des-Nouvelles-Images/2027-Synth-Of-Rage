using System;
using UnityEngine;

using SynthOfRage.Scripts.Gameplay.Common.InputCommands;
using SynthOfRage.Scripts.Gameplay.Interfaces;
using SynthOfRage.Scripts.Gameplay.Common.StateMachine;

namespace SynthOfRage.Scripts.Gameplay.Unit
{
    /// <summary>
    /// Base class for all units (or "entities") from player to enemies.<br/>
    /// Contains all data and logic shared between units.
    /// </summary>
    [RequireComponent(typeof(FSM))]
    public abstract class UnitBase : MonoBehaviour, IDamageable
    {
        #region Events

        public Action<float> OnHurt;

        #endregion

        /// <summary>The delay before the command buffer reset. Mostly important for the <see cref="Player.Avatar">Avatar</see></summary>
        [Header("Internals")]
        [SerializeField] private float _bufferResetDelay = 1.5f;

        public InputBuffer InputBuffer { get; private set; }
        public FSM FSM { get; protected set; }

        [Header("Gameplay")]
        [SerializeField] private int _maxHP;

        public int MaxHP => _maxHP;
        public int HP { get; private set; }
        public int HPRatio => HP / MaxHP;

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

        public virtual void Hit(int amount)
        {
            HP = Mathf.Clamp(HP - Mathf.Abs(amount), 0, MaxHP);
            OnHurt.Invoke(HPRatio);
        }
    }
}
