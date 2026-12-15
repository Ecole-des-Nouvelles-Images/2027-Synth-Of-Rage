using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace SynthOfRage.Scripts.Gameplay.Unit.Movement.Transitions
{
    /// <summary>
    /// Directional connection settings between two MovementSpaces.
    /// Blend geometry and easing are evaluated directly at runtime; no LUT or bake data exists.
    /// </summary>
    [Serializable]
    public sealed class MovementSpaceConnection
    {
        [FormerlySerializedAs("target")] [SerializeField] private MovementSpace _target;

        [FormerlySerializedAs("blendEnabled")]
        [Header("Blend")]
        [SerializeField] private bool _blendEnabled = true;
        [FormerlySerializedAs("blendNormalizedFromSource")] [SerializeField, Range(-1f, 0f)] private float _blendNormalizedFromSource = -0.25f;
        [FormerlySerializedAs("blendNormalizedIntoTarget")] [SerializeField, Range(0f, 1f)] private float _blendNormalizedIntoTarget = 0.25f;
        [FormerlySerializedAs("blendCurve")] [SerializeField] private AnimationCurve _blendCurve =
            AnimationCurve.Linear(0f, 0f, 1f, 1f);

        [FormerlySerializedAs("targetEntryBoundary")]
        [Header("Target Entry")]
        [SerializeField] private MovementSpace.Boundary _targetEntryBoundary =
            MovementSpace.Boundary.DepthMin;

        // When both offsets are zero, retain a small automatic blend zone on each side.
        public const float ZeroOffsetFallbackNormalized = 0.05f;

        public MovementSpace Target => _target;
        public bool BlendEnabled => _blendEnabled;
        public float BlendNormalizedFromSource => _blendNormalizedFromSource;
        public float BlendNormalizedIntoTarget => _blendNormalizedIntoTarget;
        public AnimationCurve BlendCurve => _blendCurve;
        public MovementSpace.Boundary TargetEntryBoundary => _targetEntryBoundary;

        public void GetEffectiveBlendDistances(
            float sourceMovementLength,
            float targetMovementLength,
            out float sourceDistance,
            out float targetDistance)
        {
            sourceDistance = sourceMovementLength * Mathf.Abs(_blendNormalizedFromSource);
            targetDistance = targetMovementLength * _blendNormalizedIntoTarget;

            if (sourceDistance + targetDistance <= Mathf.Epsilon)
            {
                sourceDistance = sourceMovementLength * ZeroOffsetFallbackNormalized;
                targetDistance = targetMovementLength * ZeroOffsetFallbackNormalized;
            }
        }

        public void Validate()
        {
            _blendNormalizedFromSource = Mathf.Clamp(_blendNormalizedFromSource, -1f, 0f);
            _blendNormalizedIntoTarget = Mathf.Clamp01(_blendNormalizedIntoTarget);
            if (_blendCurve == null)
                _blendCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
        }
    }
}