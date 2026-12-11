using System.Collections.Generic;
using SynthOfRage.Scripts.Debug;
using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.Common.InputCommands
{
    /// <summary>
    /// Compatible with every <see cref="SynthOfRage.Scripts.Gameplay.Unit.UnitBase">UnitBase</see>, this class is responsible for holding <see cref="InputCommand"/> and managing their lifecycle.<br/>
    /// It does so through a bounded buffer, which will be consumed by the unit's <see cref="SynthOfRage.Scripts.Gameplay.Common.StateMachine.FSM">FSM</see>.<br/>
    /// The newest command always sits on top of the buffer; when the buffer overflows, the oldest commands are dropped to free space.
    /// </summary>
    public class InputBuffer
    {
        private const int DefaultCapacity = 1;

        /// <summary>
        /// The buffered commands, oldest first. The top of the buffer (the newest command, read and consumed first)
        /// is the <see cref="LinkedList{T}.Last"/> node; overflow drops nodes from the <see cref="LinkedList{T}.First"/> side.
        /// </summary>
        public LinkedList<InputCommand> Commands { get; private set; } = new();

        /// <summary>Amount of <b>frames</b> the buffer stay alive.<br/>Defines the input tolerance to anticipate inputs.</summary>
        public float BufferLifetime { get; private set; }
        public int Capacity { get; private set; }

        private float _bufferResetTimer;

        public InputBuffer(float bufferLifetime, int capacity = DefaultCapacity)
        {
            Capacity = capacity;
            BufferLifetime = bufferLifetime;
            _bufferResetTimer = BufferLifetime;
        }

        /// <summary>
        /// Insert a new command on top of the buffer.<br/>
        /// If the buffer is already full, the oldest commands are dropped to free space.
        /// </summary>
        /// <param name="command">The command to put on top of the buffer.</param>
        public void Stack(InputCommand command)
        {
            if (!CheckCommandValidity(command)) return;

            while (Commands.Count >= Capacity)
                Commands.RemoveFirst();

            Commands.AddLast(command);
            ResetBufferTimer();
        }

        /// <summary>Read and consume the top (newest) stacked <see cref="InputCommand"/> from the buffer.</summary>
        /// <returns>The buffer's last pushed command, or a special <see cref="InputCommand.Empty">Empty</see> command if the buffer is empty.</returns>
        public InputCommand Consume()
        {
            if (Commands.Count <= 0) return InputCommand.Empty;

            InputCommand command = Commands.Last.Value;
            Commands.RemoveLast();
            return command;
        }

        public void ClearBuffer()
        {
            if (Commands.Count <= 0) return;

            Commands.Clear();
            Log.Info("Buffer cleared"); // TODO: Debug log
            ResetBufferTimer();
        }

        /// <summary>Handles the update of the input buffer, resetting it at fixed frame delay if unconsumed.<br/></summary>
        /// <remarks>
        /// Relies on a <see cref="MonoBehaviour"/> to update itself !
        /// Should be updated in <c>FixedUpdated only !</c>
        /// </remarks>
        public void ManageLifecycle()
        {
            if (_bufferResetTimer <= 0)
            {
                ClearBuffer();
            }

            _bufferResetTimer--;
        }

        private bool CheckCommandValidity(InputCommand command)
        {
            if (command.IsEmpty) return false;

            // Strictly greater: an equal-priority command never replaces the buffered one (no double-stacking
            // the same action, e.g. LightAttack over a buffered LightAttack) — only a stronger command displaces it.
            if (Commands.Count > 0)
                return command.Priority > Commands.Last.Value.Priority;

            return true;
        }

        private void ResetBufferTimer()
        {
            _bufferResetTimer = BufferLifetime;
        }
    }
}
