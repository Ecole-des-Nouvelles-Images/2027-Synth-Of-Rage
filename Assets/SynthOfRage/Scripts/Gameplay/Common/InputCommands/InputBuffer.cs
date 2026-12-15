using System.Collections.Generic;
using SynthOfRage.Scripts.Debug;

namespace SynthOfRage.Scripts.Gameplay.Common.InputCommands
{
    /// <summary>
    /// Compatible with every <see cref="SynthOfRage.Scripts.Gameplay.Unit.UnitBase">UnitBase</see>, this class is responsible for holding <see cref="InputCommand"/> and managing their lifecycle.<br/>
    /// It does so through a bounded buffer, which will be consumed by the unit's <see cref="SynthOfRage.Scripts.Gameplay.Common.StateMachine.FSM">FSM</see>.<br/>
    /// The newest command always sits on top of the buffer; when the buffer overflows, the oldest commands are dropped to free space.
    /// <br/>
    /// A stacked command stays alive for <see cref="BufferLifetime"/> fixed frames (aged by <see cref="ManageLifecycle"/>),
    /// which is what gives the player a small window to anticipate inputs before the current state can react.
    /// </summary>
    public class InputBuffer
    {
        private const int DefaultCapacity = 1;

        /// <summary>Default lifetime (fixed frames) used by the parameterless constructor: 90 frames = 1.5 s at 60 fixed fps.</summary>
        public const int DefaultBufferLifetimeFrames = 90;

        /// <summary>
        /// The buffered commands, oldest first. The top of the buffer (the newest command, read and consumed first)
        /// is the <see cref="LinkedList{T}.Last"/> node; overflow drops nodes from the <see cref="LinkedList{T}.First"/> side.
        /// </summary>
        public LinkedList<InputCommand> Commands { get; private set; } = new();

        /// <summary>Amount of <b>fixed frames</b> a stacked command stays alive before the buffer resets.<br/>Defines the input tolerance to anticipate inputs. One frame = one <see cref="SynthOfRage.Scripts.Gameplay.Common.StateMachine.FSM">FSM</see> <c>FixedUpdate</c>.<br/><b>Negative = infinite</b>: the buffer never expires on its own (0 = expires on the next frame) — intended for AI units that anticipate their moves early.</summary>
        public int BufferLifetime { get; private set; }
        public int Capacity { get; private set; }

        private int _bufferResetTimer;

        public InputBuffer(int bufferLifetimeFrames, int capacity = DefaultCapacity)
        {
            Capacity = capacity;
            BufferLifetime = bufferLifetimeFrames;
            _bufferResetTimer = BufferLifetime;
        }

        /// <summary>Parameterless constructor (e.g. for <c>= new()</c> property initializers): uses <see cref="DefaultBufferLifetimeFrames"/>.</summary>
        public InputBuffer() : this(DefaultBufferLifetimeFrames)
        {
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

        /// <summary>
        /// Re-insert a command on top of the buffer <b>without restarting its lifetime</b> (unlike <see cref="Stack"/>).<br/>
        /// Used by the FSM when a consumed command cannot act yet (current state not cancellable / not over):
        /// the command is re-buffered and takes the slot once the current state yields, but still expires
        /// <see cref="BufferLifetime"/> frames after the original input.
        /// </summary>
        /// <param name="command">The command to put back on top of the buffer.</param>
        public void Restack(InputCommand command)
        {
            if (!CheckCommandValidity(command)) return;

            while (Commands.Count >= Capacity)
                Commands.RemoveFirst();

            Commands.AddLast(command);
        }

        public void ClearBuffer()
        {
            if (Commands.Count <= 0) return;

            Commands.Clear();
            Log.Info("Buffer cleared"); // TODO: Debug log
            ResetBufferTimer();
        }

        /// <summary>Age the buffer by one fixed frame, clearing it once <see cref="BufferLifetime"/> frames elapsed since the last <see cref="Stack"/> call.<br/></summary>
        /// <remarks>
        /// Called once per logical frame by the unit's <see cref="SynthOfRage.Scripts.Gameplay.Common.StateMachine.FSM"/> (<c>FixedUpdate</c>) - never from <c>Update</c>.<br/>
        /// A <b>negative</b> <see cref="BufferLifetime"/> disables the aging entirely: the buffer never expires (AI use-case).
        /// </remarks>
        public void ManageLifecycle()
        {
            if (BufferLifetime < 0) return; // infinite lifetime: never expire

            if (Commands.Count <= 0) return;

            if (--_bufferResetTimer <= 0)
            {
                ClearBuffer();
            }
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
