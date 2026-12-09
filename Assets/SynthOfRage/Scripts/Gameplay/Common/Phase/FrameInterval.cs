using System;

namespace SynthOfRage.Scripts.Gameplay.Common.Phase
{
    /// <summary>A small, serializable structure that references an interval of frames, useful for determining durations.</summary>
    /// <remarks>Compatible with old <c>int</c> tuples.</remarks>
    [Serializable]
    public struct FrameInterval : IEquatable<FrameInterval>
    {
        public int Start;
        public int End;

        /// <summary>Whether the owning state can be canceled by an incoming command while this phase is active (see <see cref="SynthOfRage.Scripts.Gameplay.SO.States.StateSO.IsCancellableAt">StateSO.IsCancellableAt</see>).</summary>
        public bool Cancellable;

        public FrameInterval(int start, int end, bool cancellable = false)
        {
            Start = start;
            End = end;
            Cancellable = cancellable;
        }

        #region Operators & Equality

        /// <summary>Allows using a <see cref="FrameInterval"/> where a <c>(int start, int end)</c> tuple is expected.</summary>
        public static implicit operator (int start, int end)(FrameInterval range) => (range.Start, range.End);

        /// <summary>Allows assigning a <c>(int start, int end)</c> tuple to a <see cref="FrameInterval"/>.</summary>
        public static implicit operator FrameInterval((int start, int end) range) => new(range.start, range.end);

        public override string ToString() => $"[{Start.ToString()}, {End.ToString()}]";

        public bool Equals(FrameInterval other)
        {
            return Start == other.Start && End == other.End && Cancellable == other.Cancellable;
        }

        public override bool Equals(object obj)
        {
            return obj is FrameInterval other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Start, End, Cancellable);
        }

        #endregion
    }
}
