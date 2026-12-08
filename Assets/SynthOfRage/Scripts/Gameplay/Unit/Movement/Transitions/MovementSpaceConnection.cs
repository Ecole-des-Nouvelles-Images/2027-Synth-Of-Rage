using System;
using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.Unit.MovementSpaces.Transitions
{
    /// <summary>
    /// Directional connection settings between two MovementSpaces.
    /// Blend geometry and easing are evaluated directly at runtime; no LUT or bake data exists.
    /// </summary>
    [Serializable]
    public sealed class MovementSpaceConnection
    {
        [SerializeField] private MovementSpace target;

        [Header("Blend")]
        [SerializeField] private bool blendEnabled = true;
        [SerializeField, Range(-1f, 0f)] private float blendNormalizedFromSource = -0.25f;
        [SerializeField, Range(0f, 1f)] private float blendNormalizedIntoTarget = 0.25f;
        [SerializeField] private AnimationCurve blendCurve =
            AnimationCurve.Linear(0f, 0f, 1f, 1f);

        [Header("Target Entry")]
        [SerializeField] private MovementSpace.Boundary targetEntryBoundary =
            MovementSpace.Boundary.DepthMin;

        // When both offsets are zero, retain a small automatic blend zone on each side.
        public const float ZeroOffsetFallbackNormalized = 0.05f;

        public MovementSpace Target => target;
        public bool BlendEnabled => blendEnabled;
        public float BlendNormalizedFromSource => blendNormalizedFromSource;
        public float BlendNormalizedIntoTarget => blendNormalizedIntoTarget;
        public AnimationCurve BlendCurve => blendCurve;
        public MovementSpace.Boundary TargetEntryBoundary => targetEntryBoundary;

        public void GetEffectiveBlendDistances(
            float sourceMovementLength,
            float targetMovementLength,
            out float sourceDistance,
            out float targetDistance)
        {
            sourceDistance = sourceMovementLength * Mathf.Abs(blendNormalizedFromSource);
            targetDistance = targetMovementLength * blendNormalizedIntoTarget;

            if (sourceDistance + targetDistance <= Mathf.Epsilon)
            {
                sourceDistance = sourceMovementLength * ZeroOffsetFallbackNormalized;
                targetDistance = targetMovementLength * ZeroOffsetFallbackNormalized;
            }
        }

        public void Validate()
        {
            blendNormalizedFromSource = Mathf.Clamp(blendNormalizedFromSource, -1f, 0f);
            blendNormalizedIntoTarget = Mathf.Clamp01(blendNormalizedIntoTarget);
            if (blendCurve == null)
                blendCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
        }
    }
}