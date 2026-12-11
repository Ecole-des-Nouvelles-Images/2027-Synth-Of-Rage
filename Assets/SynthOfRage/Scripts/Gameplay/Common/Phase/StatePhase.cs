using System;
using System.Collections.Generic;
using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.Common.Phase
{
    [Serializable]
    public class StatePhase
    {
        [DictionaryDisplay(keyLabel = "Phase", valueLabel = "Interval", keyColumnFraction = 0.3f)]
        [SerializeField] private Dictionary<EPhaseType, FrameInterval> _sequence;
        public Dictionary<EPhaseType, FrameInterval> Phases => _sequence;

        private Dictionary<EPhaseType, FrameInterval> _cachedSource;
        private int _cachedCount;
        private int _cachedDuration;

        /// <summary>Frame span covered by the sequence: highest <see cref="FrameInterval.End"/> minus lowest <see cref="FrameInterval.Start"/>, or 0 when the dictionary is null or empty.</summary>
        /// <remarks>Cached: the span is recomputed only when the dictionary reference or its entry count changes.</remarks>
        public int FrameSpan
        {
            get
            {
                if (_sequence == null || _sequence.Count == 0)
                    return 0;

                if (!ReferenceEquals(_cachedSource, _sequence) || _cachedCount != _sequence.Count)
                {
                    int lowestStart = int.MaxValue;
                    int highestEnd = int.MinValue;

                    foreach (FrameInterval interval in _sequence.Values)
                    {
                        if (interval.Start < lowestStart)
                            lowestStart = interval.Start;
                        if (interval.End > highestEnd)
                            highestEnd = interval.End;
                    }

                    _cachedDuration = highestEnd - lowestStart;
                    _cachedSource = _sequence;
                    _cachedCount = _sequence.Count;
                }

                return _cachedDuration;
            }
        }

        /// <summary>True iff at least one phase interval is marked <see cref="FrameInterval.Cancellable"/> — the phase-derived state-level cancellability consumed by <c>StateSO.IsCancellable</c>. Not cached: the flag is toggled per row in the inspector and this is read on the hot path of tiny dictionaries only.</summary>
        public bool AnyCancellable
        {
            get
            {
                if (Phases == null)
                    return false;

                foreach (FrameInterval interval in Phases.Values)
                    if (interval.Cancellable)
                        return true;

                return false;
            }
        }

        public EPhaseType GetCurrentPhase(int currentFrame)
        {
            return TryGetIntervalAt(currentFrame, out FrameInterval interval) ? GetKeyOf(interval) : EPhaseType.None;
        }

        /// <summary>Finds the phase interval covering <paramref name="currentFrame"/> ([Start, End] inclusive), if any.</summary>
        public bool TryGetIntervalAt(int currentFrame, out FrameInterval interval)
        {
            if (Phases != null)
                foreach (KeyValuePair<EPhaseType, FrameInterval> entry in Phases)
                {
                    if (currentFrame >= entry.Value.Start && currentFrame <= entry.Value.End)
                    {
                        interval = entry.Value;
                        return true;
                    }
                }

            interval = default;
            return false;
        }

        private EPhaseType GetKeyOf(FrameInterval interval)
        {
            foreach (KeyValuePair<EPhaseType, FrameInterval> entry in Phases)
            {
                if (entry.Value.Equals(interval))
                    return entry.Key;
            }
            return EPhaseType.None;
        }
    }
}
