using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.Unit.MovementSpaces.Transitions
{
    /// <summary>
    /// Calculates an orthogonal, outside-corner transition path between two MovementSpaces.
    /// Projects the pawn onto the closest leg, then evaluates the authored AnimationCurve.
    /// Returns rotation data only; the player controller owns rotation application.
    /// No LUT, bake data, runtime allocation, or closest-point search is used.
    /// </summary>
    public sealed class MovementSpaceTransitionBlender
    {
        public struct BlendResult
        {
            public bool IsBlending;
            public MovementSpace Source;
            public MovementSpace Target;
            public float Progress;
            public float GeometricProgress;
            public float DistanceToCorridor;
            public Vector3 CorridorPoint;
            public Vector3 CorridorTangent;
            public Quaternion Rotation;
            public MovementSpace.Boundary SourceBoundary;
            public MovementSpace.Boundary TargetBoundary;
            public Vector3 WorldStart;
            public Vector3 WorldCorner;
            public Vector3 WorldEnd;
        }

        public bool BlendingCalculation(
            MovementSpace source,
            MovementSpace.Boundary sourceBoundary,
            Vector3 worldPosition,
            out BlendResult result,
            bool allowPastEnd = false,
            float normalizedAlongBoundary = -1f)
        {
            result = default;
            if (source == null)
                return false;

            MovementSpaceConnection connection = source.GetConnection(sourceBoundary);
            if (connection == null || !connection.BlendEnabled ||
                connection.Target == null || connection.Target == source ||
                connection.BlendCurve == null)
                return false;

            MovementSpace target = connection.Target;

            if (!allowPastEnd &&
                (sourceBoundary == MovementSpace.Boundary.SideLeft ||
                 sourceBoundary == MovementSpace.Boundary.SideRight))
            {
                if (!source.IsWithinDepthLimits(worldPosition) ||
                    !target.IsWithinDepthLimits(worldPosition))
                    return false;
            }

            connection.GetEffectiveBlendDistances(
                source.GetMovementLength(sourceBoundary),
                target.GetMovementLength(connection.TargetEntryBoundary),
                out float sourceBlendDistance,
                out float targetBlendDistance);

            float sideProgress = normalizedAlongBoundary >= 0f
                ? Mathf.Clamp01(normalizedAlongBoundary)
                : source.GetBoundaryAlongProgress(sourceBoundary, worldPosition);

            Vector3 sourceBoundaryPoint = source.GetBoundaryWorldPoint(sourceBoundary, sideProgress);
            Vector3 blendStart = sourceBoundaryPoint +
                source.GetInsideDirection(sourceBoundary) * sourceBlendDistance;

            Vector3 targetBoundaryPoint = target.GetBoundaryWorldPoint(
                connection.TargetEntryBoundary,
                sideProgress);
            Vector3 blendEnd = targetBoundaryPoint +
                target.GetInsideDirection(connection.TargetEntryBoundary) * targetBlendDistance;

            Vector3 sourceTravel = -source.GetInsideDirection(sourceBoundary);
            Vector3 targetTravel = target.GetInsideDirection(connection.TargetEntryBoundary);
            sourceTravel.y = 0f;
            targetTravel.y = 0f;

            if (!TryGetOutsideCorner(
                    blendStart,
                    blendEnd,
                    sourceTravel,
                    targetTravel,
                    out Vector3 corner,
                    out float firstLength,
                    out float secondLength))
                return false;

            Vector3 startXZ = FlattenXZ(blendStart);
            Vector3 cornerXZ = FlattenXZ(corner);
            Vector3 endXZ = FlattenXZ(blendEnd);
            Vector3 positionXZ = FlattenXZ(worldPosition);

            Vector3 sourceDirection = (cornerXZ - startXZ).normalized;
            Vector3 targetDirection = (endXZ - cornerXZ).normalized;

            Vector3 firstClosest = startXZ + sourceDirection * Mathf.Clamp(
                Vector3.Dot(positionXZ - startXZ, sourceDirection), 0f, firstLength);
            float firstError = (positionXZ - firstClosest).sqrMagnitude;

            float secondAlong = Vector3.Dot(positionXZ - cornerXZ, targetDirection);
            float secondClosest = Mathf.Clamp(secondAlong, 0f, secondLength);
            Vector3 secondPoint = cornerXZ + targetDirection * secondClosest;
            float secondError = (positionXZ - secondPoint).sqrMagnitude;

            bool useSecondLeg = secondError < firstError ||
                                (allowPastEnd && secondAlong > secondLength);
            float firstAlong = Vector3.Dot(positionXZ - startXZ, sourceDirection);

            if (!useSecondLeg && firstAlong < 0f)
                return false;

            float rawProgress = useSecondLeg
                ? (firstLength + secondAlong) / (firstLength + secondLength)
                : firstAlong / (firstLength + secondLength);

            if (rawProgress < 0f || (!allowPastEnd && rawProgress > 1f))
                return false;

            float geometricProgress = Mathf.Clamp01(rawProgress);
            float curvedProgress = Mathf.Clamp01(connection.BlendCurve.Evaluate(geometricProgress));

            Vector3 corridorPoint = useSecondLeg
                ? secondPoint
                : firstClosest;
            Vector3 corridorTangent = useSecondLeg
                ? targetDirection
                : sourceDirection;

            Vector3 sourceLocal = source.WorldToLocalPointCached(worldPosition);
            if (!source.IsPastBoundary(sourceLocal, sourceBoundary))
            {
                float distanceToBoundary = source.GetDistanceToBoundary(sourceLocal, sourceBoundary);
                if (distanceToBoundary > sourceBlendDistance)
                    return false;
            }

            result = new BlendResult
            {
                IsBlending = true,
                Source = source,
                Target = target,
                Progress = curvedProgress,
                GeometricProgress = geometricProgress,
                DistanceToCorridor = (positionXZ - corridorPoint).magnitude,
                CorridorPoint = corridorPoint,
                CorridorTangent = corridorTangent,
                Rotation = Quaternion.Slerp(source.transform.rotation, target.transform.rotation, curvedProgress),
                SourceBoundary = sourceBoundary,
                TargetBoundary = connection.TargetEntryBoundary,
                WorldStart = blendStart,
                WorldCorner = corner,
                WorldEnd = blendEnd
            };

            if (geometricProgress >= 1f)
                result.Rotation = target.transform.rotation;

            return true;
        }

        public bool TryGetCorridorPath(
            MovementSpace source,
            MovementSpace.Boundary sourceBoundary,
            out Vector3[] points)
        {
            points = null;
            if (source == null)
                return false;

            MovementSpaceConnection connection = source.GetConnection(sourceBoundary);
            if (connection == null || !connection.BlendEnabled ||
                connection.Target == null || connection.Target == source)
                return false;

            connection.GetEffectiveBlendDistances(
                source.GetMovementLength(sourceBoundary),
                connection.Target.GetMovementLength(connection.TargetEntryBoundary),
                out float sourceDistance,
                out float targetDistance);

            Vector3 start = source.GetBoundaryWorldPoint(sourceBoundary) +
                source.GetInsideDirection(sourceBoundary) * sourceDistance;
            Vector3 end = connection.Target.GetBoundaryWorldPoint(connection.TargetEntryBoundary) +
                connection.Target.GetInsideDirection(connection.TargetEntryBoundary) * targetDistance;

            if (!TryGetOutsideCorner(
                    start,
                    end,
                    -source.GetInsideDirection(sourceBoundary),
                    connection.Target.GetInsideDirection(connection.TargetEntryBoundary),
                    out Vector3 corner,
                    out _,
                    out _))
                return false;

            points = new[] { start, corner, end };
            return true;
        }

        public static bool TryGetOutsideCorner(
            Vector3 start,
            Vector3 end,
            Vector3 sourceTravel,
            Vector3 targetTravel,
            out Vector3 corner,
            out float firstLength,
            out float secondLength)
        {
            corner = default;
            firstLength = 0f;
            secondLength = 0f;

            start.y = 0f;
            end.y = 0f;
            sourceTravel.y = 0f;
            targetTravel.y = 0f;

            if (sourceTravel.sqrMagnitude <= 0.0001f ||
                targetTravel.sqrMagnitude <= 0.0001f)
                return false;

            sourceTravel.Normalize();
            targetTravel.Normalize();

            float cross = sourceTravel.x * targetTravel.z -
                          sourceTravel.z * targetTravel.x;
            if (Mathf.Abs(cross) <= 0.0001f)
                return false;

            Vector3 delta = end - start;
            firstLength =
                (delta.x * targetTravel.z - delta.z * targetTravel.x) / cross;
            secondLength =
                (sourceTravel.x * delta.z - sourceTravel.z * delta.x) / cross;

            if (firstLength < 0f || secondLength < 0f)
                return false;

            float directDistance = delta.magnitude;
            float pathLength = firstLength + secondLength;

            // When the two travel directions are almost parallel, their
            // mathematical intersection can be hundreds of units away even
            // though the blend endpoints are close together. That creates a
            // remote corner and makes the pawn snap to the far leg as soon as
            // the blend becomes active. A valid outside turn must stay local
            // to the two blend endpoints.
            if (directDistance <= 0.0001f ||
                pathLength <= 0.0001f ||
                pathLength > directDistance * 2.5f)
                return false;

            corner = start + sourceTravel * firstLength;
            corner.y = (start.y + end.y) * 0.5f;
            return true;
        }

        private static Vector3 FlattenXZ(Vector3 position)
        {
            position.y = 0f;
            return position;
        }
    }
}