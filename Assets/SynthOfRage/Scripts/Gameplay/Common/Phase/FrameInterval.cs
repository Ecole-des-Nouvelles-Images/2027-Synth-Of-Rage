using System;

namespace SynthOfRage.Scripts.Gameplay.Common.Phase
{
    /// <summary>A small, serializable structure that references an interval of frames, useful for determining durations.</summary>
    /// <remarks>Compatible with old <c>int</c> tuples.</remarks>
    [Serializable]
    public struct FrameInterval
    {
        public int Start;
        public int End;

        public FrameInterval(int start, int end)
        {
            Start = start;
            End = end;
        }

        /// <summary>Allows using a <see cref="FrameInterval"/> where a <c>(int start, int end)</c> tuple is expected.</summary>
        public static implicit operator (int start, int end)(FrameInterval range) => (range.Start, range.End);

        /// <summary>Allows assigning a <c>(int start, int end)</c> tuple to a <see cref="FrameInterval"/>.</summary>
        public static implicit operator FrameInterval((int start, int end) range) => new(range.start, range.end);

        public override string ToString() => $"[{Start.ToString()}, {End.ToString()}]";
    }
}
