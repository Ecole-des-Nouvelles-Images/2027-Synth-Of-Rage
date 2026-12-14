using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Serialization;

namespace _Old.Gameplay.Unit.Player.Movement.Utils
{
    public class MovementSpace : MonoBehaviour
    {
        public enum Boundary { DepthMin, DepthMax, SideLeft, SideRight }

        public struct BlendResult
        {
            public bool IsBlending;
            public bool IsPastEnd;
            public MovementSpace Source;
            public MovementSpace Target;
            public float T;
            public Quaternion Rotation;
            public Boundary SourceBoundary;
            public Boundary TargetBoundary;
            public Vector3 WorldStart;
            public Vector3 WorldEnd;
        }

        [FormerlySerializedAs("useDepthMin")]
        [Header("Depth Limits")]
        [SerializeField] private bool _useDepthMin = true;
        [FormerlySerializedAs("useDepthMax")] [SerializeField] private bool _useDepthMax = true;
        [FormerlySerializedAs("minDepth")] [SerializeField] private float _minDepth = -3.5f;
        [FormerlySerializedAs("maxDepth")] [SerializeField] private float _maxDepth = 3.5f;

        [FormerlySerializedAs("useSideLeft")]
        [Header("Side Limits")]
        [SerializeField] private bool _useSideLeft;
        [FormerlySerializedAs("useSideRight")] [SerializeField] private bool _useSideRight;
        [FormerlySerializedAs("minSide")] [SerializeField] private float _minSide = -5f;
        [FormerlySerializedAs("maxSide")] [SerializeField] private float _maxSide = 5f;

        [FormerlySerializedAs("depthMinConnection")]
        [Header("Connected Movement Spaces")]
        [SerializeField] private MovementSpaceConnection _depthMinConnection;
        [FormerlySerializedAs("depthMaxConnection")] [SerializeField] private MovementSpaceConnection _depthMaxConnection;
        [FormerlySerializedAs("sideLeftConnection")] [SerializeField] private MovementSpaceConnection _sideLeftConnection;
        [FormerlySerializedAs("sideRightConnection")] [SerializeField] private MovementSpaceConnection _sideRightConnection;

        [FormerlySerializedAs("showVisualBox")]
        [Header("Visual Box")]
        [SerializeField] private bool _showVisualBox = true;
        [FormerlySerializedAs("visualBoxSize")] [SerializeField] private Vector3 _visualBoxSize = new(10f, 2f, 7f);
        [FormerlySerializedAs("visualBoxOffset")] [SerializeField] private Vector3 _visualBoxOffset = new(0f, 1f, 0f);
        [FormerlySerializedAs("showBoxWire")] [SerializeField] private bool _showBoxWire = true;
        [FormerlySerializedAs("showBoxSolid")] [SerializeField] private bool _showBoxSolid;

        [FormerlySerializedAs("limitColor")]
        [Header("Visual Colors")]
        [SerializeField] private Color _limitColor = Color.red;
        [FormerlySerializedAs("passableColor")] [SerializeField] private Color _passableColor = Color.green;
        [FormerlySerializedAs("boxColor")] [SerializeField] private Color _boxColor = new(1f, 1f, 1f, 0.15f);

        [FormerlySerializedAs("showLabels")]
        [Header("Visual")]
#if UNITY_EDITOR
        [SerializeField] private bool _showLabels = true;
#endif

        [FormerlySerializedAs("showBlendDebug")]
        [Header("Blend Debug")]
        [SerializeField] private bool _showBlendDebug = true;
        [FormerlySerializedAs("blendDebugColor")] [SerializeField] private Color _blendDebugColor = Color.yellow;
        [FormerlySerializedAs("blendDebugPointRadius")] [SerializeField, Min(0.001f)] private float _blendDebugPointRadius = 0.08f;

        public bool UseDepthMin => _useDepthMin;
        public bool UseDepthMax => _useDepthMax;
        public float MinDepth => _minDepth;
        public float MaxDepth => _maxDepth;

        public bool UseSideLeft => _useSideLeft;
        public bool UseSideRight => _useSideRight;
        public float MinSide => _minSide;
        public float MaxSide => _maxSide;

        public MovementSpace DepthMinConnection => _depthMinConnection?.Target;
        public MovementSpace DepthMaxConnection => _depthMaxConnection?.Target;
        public MovementSpace SideLeftConnection => _sideLeftConnection?.Target;
        public MovementSpace SideRightConnection => _sideRightConnection?.Target;

        public MovementSpaceConnection DepthMinConnectionSettings => _depthMinConnection;
        public MovementSpaceConnection DepthMaxConnectionSettings => _depthMaxConnection;
        public MovementSpaceConnection SideLeftConnectionSettings => _sideLeftConnection;
        public MovementSpaceConnection SideRightConnectionSettings => _sideRightConnection;

        private void OnValidate()
        {
            if (_minDepth > _maxDepth) (_minDepth, _maxDepth) = (_maxDepth, _minDepth);
            if (_minSide > _maxSide) (_minSide, _maxSide) = (_maxSide, _minSide);

            _visualBoxSize.x = Mathf.Max(0.01f, _visualBoxSize.x);
            _visualBoxSize.y = Mathf.Max(0.01f, _visualBoxSize.y);
            _visualBoxSize.z = Mathf.Max(0.01f, _visualBoxSize.z);
            _blendDebugPointRadius = Mathf.Max(0.001f, _blendDebugPointRadius);

            _depthMinConnection?.Validate();
            _depthMaxConnection?.Validate();
            _sideLeftConnection?.Validate();
            _sideRightConnection?.Validate();
        }

        // =========================================================
        // BLEND
        // =========================================================

        public bool TryGetBlend(Boundary sourceBoundary, Vector3 worldPosition, out BlendResult result)
        {
            result = default;

            MovementSpaceConnection connection = GetConnection(sourceBoundary);
            if (connection == null || !connection.BlendEnabled || connection.Target == null)
                return false;

            MovementSpace target = connection.Target;

            float sourceBlendDistance = GetMovementLength(sourceBoundary) * Mathf.Abs(connection.BlendNormalizedFromSource);
            float targetBlendDistance = target.GetMovementLength(connection.TargetEntryBoundary) * connection.BlendNormalizedIntoTarget;

            if (sourceBlendDistance + targetBlendDistance <= Mathf.Epsilon)
                return false;

            Vector3 sourceBoundaryPoint = GetBoundaryWorldPoint(sourceBoundary);
            Vector3 blendStart = sourceBoundaryPoint + GetInsideDirection(sourceBoundary) * sourceBlendDistance;

            Vector3 targetBoundaryPoint = target.GetBoundaryWorldPoint(connection.TargetEntryBoundary);
            Vector3 blendEnd = targetBoundaryPoint + target.GetInsideDirection(connection.TargetEntryBoundary) * targetBlendDistance;

            Vector3 startXZ = FlattenXZ(blendStart);
            Vector3 endXZ = FlattenXZ(blendEnd);
            Vector3 positionXZ = FlattenXZ(worldPosition);
            Vector3 blendVector = endXZ - startXZ;

            float blendLengthSqr = blendVector.sqrMagnitude;
            if (blendLengthSqr <= Mathf.Epsilon)
                return false;

            Vector3 sourceLocal = transform.InverseTransformPoint(worldPosition);

            if (!IsPastSourceBoundary(sourceLocal, sourceBoundary))
            {
                float distanceToBoundary = GetDistanceToBoundary(sourceLocal, sourceBoundary);

                if (distanceToBoundary > sourceBlendDistance)
                    return false;
            }

            float geometricProgress = Vector3.Dot(positionXZ - startXZ, blendVector) / blendLengthSqr;

            // A position before the blend start is not part of this blend.
            if (geometricProgress < 0f)
                return false;

            bool isPastEnd = geometricProgress >= 1f;

            // Keep the blend detectable when a single movement step crosses
            // the complete segment. The caller can then finish the blend
            // progressively instead of switching directly to the target rotation.
            geometricProgress = Mathf.Clamp01(geometricProgress);

            float curvedProgress = connection.BlendCurve != null ? connection.BlendCurve.Evaluate(geometricProgress) : geometricProgress;
            curvedProgress = Mathf.Clamp01(curvedProgress);

            result = new BlendResult
            {
                IsBlending = true,
                IsPastEnd = isPastEnd,
                Source = this,
                Target = target,
                T = curvedProgress,
                Rotation = Quaternion.Slerp(transform.rotation, target.transform.rotation, curvedProgress),
                SourceBoundary = sourceBoundary,
                TargetBoundary = connection.TargetEntryBoundary,
                WorldStart = blendStart,
                WorldEnd = blendEnd
            };

            return true;
        }

        public bool TryGetAnyBlend(Vector3 worldPosition, out BlendResult result)
        {
            result = default;

            if (!_useDepthMin && _depthMinConnection?.Target != null && TryGetBlend(Boundary.DepthMin, worldPosition, out result))
                return true;

            if (!_useDepthMax && _depthMaxConnection?.Target != null && TryGetBlend(Boundary.DepthMax, worldPosition, out result))
                return true;

            if (!_useSideLeft && _sideLeftConnection?.Target != null && TryGetBlend(Boundary.SideLeft, worldPosition, out result))
                return true;

            if (!_useSideRight && _sideRightConnection?.Target != null && TryGetBlend(Boundary.SideRight, worldPosition, out result))
                return true;

            return false;
        }

        private static Vector3 FlattenXZ(Vector3 position)
        {
            position.y = 0f;
            return position;
        }

        // =========================================================
        // CONNECTION / BOUNDARIES
        // =========================================================

        public MovementSpaceConnection GetConnection(Boundary boundary)
        {
            return boundary switch
            {
                Boundary.DepthMin => _depthMinConnection,
                Boundary.DepthMax => _depthMaxConnection,
                Boundary.SideLeft => _sideLeftConnection,
                Boundary.SideRight => _sideRightConnection,
                _ => null
            };
        }

        public float GetMovementLength(Boundary boundary)
        {
            return boundary switch
            {
                Boundary.DepthMin or Boundary.DepthMax => Mathf.Abs(_maxDepth - _minDepth),
                Boundary.SideLeft or Boundary.SideRight => Mathf.Abs(_maxSide - _minSide),
                _ => 0f
            };
        }

        private float GetDistanceToBoundary(Vector3 localPosition, Boundary boundary)
        {
            return boundary switch
            {
                Boundary.DepthMin => localPosition.z - _minDepth,
                Boundary.DepthMax => _maxDepth - localPosition.z,
                Boundary.SideLeft => localPosition.x - _minSide,
                Boundary.SideRight => _maxSide - localPosition.x,
                _ => 0f
            };
        }

        private bool IsPastSourceBoundary(Vector3 localPosition, Boundary boundary)
        {
            return boundary switch
            {
                Boundary.DepthMin => localPosition.z < _minDepth,
                Boundary.DepthMax => localPosition.z > _maxDepth,
                Boundary.SideLeft => localPosition.x < _minSide,
                Boundary.SideRight => localPosition.x > _maxSide,
                _ => false
            };
        }

        public float GetDistanceInsideFromBoundary(Vector3 worldPosition, Boundary boundary)
        {
            Vector3 local = transform.InverseTransformPoint(worldPosition);

            return boundary switch
            {
                Boundary.DepthMin => local.z - _minDepth,
                Boundary.DepthMax => _maxDepth - local.z,
                Boundary.SideLeft => local.x - _minSide,
                Boundary.SideRight => _maxSide - local.x,
                _ => 0f
            };
        }

        public float GetBoundaryValue(Boundary boundary)
        {
            return boundary switch
            {
                Boundary.DepthMin => _minDepth,
                Boundary.DepthMax => _maxDepth,
                Boundary.SideLeft => _minSide,
                Boundary.SideRight => _maxSide,
                _ => 0f
            };
        }

        public bool IsDepthBoundary(Boundary boundary) => boundary is Boundary.DepthMin or Boundary.DepthMax;

        // =========================================================
        // GIZMOS
        // =========================================================

        private void OnDrawGizmos()
        {
            if (_showVisualBox)
                DrawVisualBox();

            if (_showBlendDebug)
                DrawAllBlendDebug();
        }

        private void DrawVisualBox()
        {
            Matrix4x4 previousMatrix = Gizmos.matrix;

            Gizmos.matrix = transform.localToWorldMatrix;

            if (_showBoxSolid)
            {
                Gizmos.color = _boxColor;
                Gizmos.DrawCube(_visualBoxOffset, _visualBoxSize);
            }

            if (_showBoxWire)
            {
                Gizmos.color = _boxColor;
                Gizmos.DrawWireCube(_visualBoxOffset, _visualBoxSize);
            }

            Gizmos.matrix = previousMatrix;

            DrawDepthLimits();
            DrawSideLimits();
        }

        private void DrawDepthLimits()
        {
            float halfWidth = _visualBoxSize.x * 0.5f;
            float halfHeight = _visualBoxSize.y * 0.5f;

            Vector3 minCenter = new(_visualBoxOffset.x, _visualBoxOffset.y, _minDepth);
            Vector3 maxCenter = new(_visualBoxOffset.x, _visualBoxOffset.y, _maxDepth);

            DrawLimitPlane(minCenter, halfWidth, halfHeight, _useDepthMin ? _limitColor : _passableColor, false);
            DrawLimitPlane(maxCenter, halfWidth, halfHeight, _useDepthMax ? _limitColor : _passableColor, false);

#if UNITY_EDITOR
            if (!_showLabels)
                return;

            Handles.Label(transform.TransformPoint(minCenter), _useDepthMin ? $"Depth Min : {_minDepth:F2} [LIMIT]" : $"Depth Min : {_minDepth:F2} [PASSABLE]");
            Handles.Label(transform.TransformPoint(maxCenter), _useDepthMax ? $"Depth Max : {_maxDepth:F2} [LIMIT]" : $"Depth Max : {_maxDepth:F2} [PASSABLE]");
#endif
        }

        private void DrawSideLimits()
        {
            float halfDepth = _visualBoxSize.z * 0.5f;
            float halfHeight = _visualBoxSize.y * 0.5f;

            Vector3 leftCenter = new(_minSide, _visualBoxOffset.y, _visualBoxOffset.z);
            Vector3 rightCenter = new(_maxSide, _visualBoxOffset.y, _visualBoxOffset.z);

            DrawLimitPlane(leftCenter, halfDepth, halfHeight, _useSideLeft ? _limitColor : _passableColor, true);
            DrawLimitPlane(rightCenter, halfDepth, halfHeight, _useSideRight ? _limitColor : _passableColor, true);

#if UNITY_EDITOR
            if (!_showLabels)
                return;

            Handles.Label(transform.TransformPoint(leftCenter), _useSideLeft ? $"Side Left : {_minSide:F2} [LIMIT]" : $"Side Left : {_minSide:F2} [PASSABLE]");
            Handles.Label(transform.TransformPoint(rightCenter), _useSideRight ? $"Side Right : {_maxSide:F2} [LIMIT]" : $"Side Right : {_maxSide:F2} [PASSABLE]");
#endif
        }

        private void DrawLimitPlane(Vector3 center, float halfHorizontal, float halfVertical, Color color, bool horizontalIsDepth)
        {
            Vector3 horizontalAxis = horizontalIsDepth ? transform.forward : transform.right;
            Vector3 verticalAxis = transform.up;
            Vector3 worldCenter = transform.TransformPoint(center);

            Vector3 bottomLeft = worldCenter - horizontalAxis * halfHorizontal - verticalAxis * halfVertical;
            Vector3 bottomRight = worldCenter + horizontalAxis * halfHorizontal - verticalAxis * halfVertical;
            Vector3 topLeft = worldCenter - horizontalAxis * halfHorizontal + verticalAxis * halfVertical;
            Vector3 topRight = worldCenter + horizontalAxis * halfHorizontal + verticalAxis * halfVertical;

            Gizmos.color = color;
            Gizmos.DrawLine(bottomLeft, bottomRight);
            Gizmos.DrawLine(bottomRight, topRight);
            Gizmos.DrawLine(topRight, topLeft);
            Gizmos.DrawLine(topLeft, bottomLeft);
        }

        private void DrawAllBlendDebug()
        {
            DrawBlendDebug(Boundary.DepthMin);
            DrawBlendDebug(Boundary.DepthMax);
            DrawBlendDebug(Boundary.SideLeft);
            DrawBlendDebug(Boundary.SideRight);
        }

        private void DrawBlendDebug(Boundary sourceBoundary)
        {
            MovementSpaceConnection connection = GetConnection(sourceBoundary);

            if (connection == null || !connection.BlendEnabled || connection.Target == null)
                return;

            MovementSpace target = connection.Target;

            float sourceBlendDistance = GetMovementLength(sourceBoundary) * Mathf.Abs(connection.BlendNormalizedFromSource);
            float targetBlendDistance = target.GetMovementLength(connection.TargetEntryBoundary) * connection.BlendNormalizedIntoTarget;

            Vector3 sourceBoundaryPoint = GetBoundaryWorldPoint(sourceBoundary);
            Vector3 blendStart = sourceBoundaryPoint + GetInsideDirection(sourceBoundary) * sourceBlendDistance;

            Vector3 targetBoundaryPoint = target.GetBoundaryWorldPoint(connection.TargetEntryBoundary);
            Vector3 blendEnd = targetBoundaryPoint + target.GetInsideDirection(connection.TargetEntryBoundary) * targetBlendDistance;

            Gizmos.color = _blendDebugColor;
            Gizmos.DrawLine(blendStart, blendEnd);
            Gizmos.DrawSphere(blendStart, _blendDebugPointRadius);
            Gizmos.DrawSphere(blendEnd, _blendDebugPointRadius);
        }

        private Vector3 GetBoundaryWorldPoint(Boundary boundary)
        {
            Vector3 localPoint = _visualBoxOffset;

            switch (boundary)
            {
                case Boundary.DepthMin: localPoint.z = _minDepth; break;
                case Boundary.DepthMax: localPoint.z = _maxDepth; break;
                case Boundary.SideLeft: localPoint.x = _minSide; break;
                case Boundary.SideRight: localPoint.x = _maxSide; break;
            }

            return transform.TransformPoint(localPoint);
        }

        private Vector3 GetInsideDirection(Boundary boundary)
        {
            return boundary switch
            {
                Boundary.DepthMin => transform.forward,
                Boundary.DepthMax => -transform.forward,
                Boundary.SideLeft => transform.right,
                Boundary.SideRight => -transform.right,
                _ => Vector3.zero
            };
        }
    }

    [Serializable]
    public class MovementSpaceConnection
    {
        [FormerlySerializedAs("target")] [SerializeField] private MovementSpace _target;

        [FormerlySerializedAs("blendEnabled")]
        [Header("Blend")]
        [SerializeField] private bool _blendEnabled = true;
        [FormerlySerializedAs("blendNormalizedFromSource")] [SerializeField, Range(-1f, 0f)] private float _blendNormalizedFromSource = -0.25f;
        [FormerlySerializedAs("blendNormalizedIntoTarget")] [SerializeField, Range(0f, 1f)] private float _blendNormalizedIntoTarget = 0.25f;
        [FormerlySerializedAs("blendCurve")] [SerializeField] private AnimationCurve _blendCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);

        [FormerlySerializedAs("targetEntryBoundary")]
        [Header("Target Entry")]
        [SerializeField] private MovementSpace.Boundary _targetEntryBoundary = MovementSpace.Boundary.DepthMin;

        public MovementSpace Target => _target;
        public bool BlendEnabled => _blendEnabled;
        public float BlendNormalizedFromSource => _blendNormalizedFromSource;
        public float BlendNormalizedIntoTarget => _blendNormalizedIntoTarget;
        public AnimationCurve BlendCurve => _blendCurve;
        public MovementSpace.Boundary TargetEntryBoundary => _targetEntryBoundary;

        public void Validate()
        {
            _blendNormalizedFromSource = Mathf.Clamp(_blendNormalizedFromSource, -1f, 0f);
            _blendNormalizedIntoTarget = Mathf.Clamp01(_blendNormalizedIntoTarget);
            _blendCurve ??= AnimationCurve.Linear(0f, 0f, 1f, 1f);
        }
    }
}