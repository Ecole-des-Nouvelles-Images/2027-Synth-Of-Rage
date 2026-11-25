using System.Collections.Generic;
using SynthOfRage.Scripts.Debug;
using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.Common.InputCommands
{
    public class InputBuffer
    {
        private const int StackSize = 1;

        public Stack<InputCommand> Commands { get; private set; } = new(StackSize);

        private readonly float _bufferResetDelay;
        private float _bufferResetTimer;

        public InputBuffer(float bufferResetDelay)
        {
            _bufferResetDelay = bufferResetDelay;
            _bufferResetTimer = _bufferResetDelay;
        }

        public void StackInputCommand(InputCommand command)
        {
            if (!CheckCommandValidity(command)) return;

            if (Commands.Count >= StackSize)
                Commands.Pop();

            Commands.Push(command);
            ResetBufferTimer();

            Log.Info($"{Commands.Peek().GetType().Name} >> ADDED | Taille de la stack : {Commands.Count}");
        }

        public void ClearBuffer()
        {
            if (Commands.Count > 0)
            {
                Commands.Clear();
                Log.Info("Buffer cleared"); // TODO: Debug log
                ResetBufferTimer();
            }
        }

        /// <summary>
        /// This method handles the update of the input buffer, resetting it at fixed delay if unconsumed.<br/>
        /// Relies on a <see cref="MonoBehaviour"/> to update itself !
        /// </summary>
        public void ManageLifecycle()
        {
            if (_bufferResetTimer <= 0)
            {
                ClearBuffer();
            }

            _bufferResetTimer -= Time.deltaTime;
        }

        private bool CheckCommandValidity(InputCommand command)
        {
            if (command == null) return false;

            if (Commands.TryPeek(out InputCommand stackPeek))
                return command.Priority > stackPeek.Priority;

            return true;
        }

        private void ResetBufferTimer()
        {
            _bufferResetTimer = _bufferResetDelay;
        }
    }
}
