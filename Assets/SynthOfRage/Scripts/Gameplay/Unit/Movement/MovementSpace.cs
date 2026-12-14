using System.Collections.Generic;
using SynthOfRage.Scripts.Debug.MovementSpace;
using SynthOfRage.Scripts.Gameplay.Unit.Movement.Boundaries;
using SynthOfRage.Scripts.Gameplay.Unit.Movement.Transitions;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Serialization;

namespace SynthOfRage.Scripts.Gameplay.Unit.Movement
{
    [DisallowMultipleComponent]
    public sealed partial class MovementSpace : MonoBehaviour
    {
        public enum Boundary
        {
            DepthMin,
            DepthMax,
            SideLeft,
            SideRight
        }

        [FormerlySerializedAs("centerPos")]
        [Header("Movement Space")]
        [SerializeField] private Vector3 _centerPos;
        [FormerlySerializedAs("size")] [SerializeField] private Vector3 _size = new Vector3(10f, 2f, 7f);

        [FormerlySerializedAs("internalPlayer")]
        [Header("Players")]
        [SerializeField] private List<GameObject> _internalPlayer = new List<GameObject>(4);

        [FormerlySerializedAs("boundaries")]
        [Header("Boundaries")]
        [SerializeField] private MSBoundary _boundaries = new MSBoundary(new Vector3(10f, 2f, 7f));

        [FormerlySerializedAs("depthMinConnection")]
        [Header("Connections")]
        [SerializeField] private MovementSpaceConnection _depthMinConnection = new MovementSpaceConnection();
        [FormerlySerializedAs("depthMaxConnection")] [SerializeField] private MovementSpaceConnection _depthMaxConnection = new MovementSpaceConnection();
        [FormerlySerializedAs("sideLeftConnection")] [SerializeField] private MovementSpaceConnection _sideLeftConnection = new MovementSpaceConnection();
        [FormerlySerializedAs("sideRightConnection")] [SerializeField] private MovementSpaceConnection _sideRightConnection = new MovementSpaceConnection();

        [FormerlySerializedAs("debugger")]
        [Header("Debug")]
        [SerializeField] private MovementSpaceDebugger _debugger = new MovementSpaceDebugger();

        private readonly MovementSpaceTransitionBlender _transitionBlender =
            new MovementSpaceTransitionBlender();

        // A player keeps the same outgoing boundary for the whole transition.
        // This prevents overlapping blend corridors from switching the rotation
        // target from one FixedUpdate to the next.
        private sealed class ActiveTransition
        {
            public Boundary SourceBoundary;
            public MovementSpace Target;
            public float NormalizedAlongBoundary;
            public float GeometricProgress; // TODO: Unused variable ?
        }

        private readonly Dictionary<GameObject, ActiveTransition> _activeTransitions = new Dictionary<GameObject, ActiveTransition>();

        private sealed class PlayerRegistration
        {
            public IMovementSpaceParticipant Participant;
            public IMovementSpaceRotationReceiver RotationReceiver;
        }

        // Component contracts are cached at trigger registration, never queried
        // during movement processing.
        private readonly Dictionary<GameObject, PlayerRegistration> _playerRegistrations =
            new Dictionary<GameObject, PlayerRegistration>();

        // Global exclusive ownership prevents overlapping trigger volumes from
        // registering one pawn in two MovementSpaces, even without a participant
        // implementation on the controlled GameObject.
        [AutoStaticsCleanup] private static readonly Dictionary<GameObject, MovementSpace> _playerOwners = new Dictionary<GameObject, MovementSpace>();

        // Immutable runtime snapshot: rebuilt only when the component is initialized/validated.
        private Matrix4x4 _cachedWorldToLocal;
        private Matrix4x4 _cachedLocalToWorld;
        private Vector3 _cachedCenterWorld;
        private Quaternion _cachedWorldRotation;
        private Vector3 _cachedMin;
        private Vector3 _cachedMax;
        private bool _cachedLeftLimit;
        private bool _cachedRightLimit;
        private bool _cachedFrontLimit;
        private bool _cachedBackLimit;
        private bool _boundsCacheReady;

        public Vector3 CenterPos => _centerPos;
        public Vector3 Size => _size;
        public IReadOnlyList<GameObject> InternalPlayer => _internalPlayer;
        public MSBoundary Boundaries => _boundaries;
        public MovementSpaceDebugger Debugger => _debugger;

        public MovementSpaceConnection DepthMinConnectionSettings => _depthMinConnection;
        public MovementSpaceConnection DepthMaxConnectionSettings => _depthMaxConnection;
        public MovementSpaceConnection SideLeftConnectionSettings => _sideLeftConnection;
        public MovementSpaceConnection SideRightConnectionSettings => _sideRightConnection;

        private void Awake()
        {
            EnsureRuntimeData();
        }

        private void OnValidate()
        {
            _size.x = Mathf.Max(0.01f, _size.x);
            _size.y = Mathf.Max(0.01f, _size.y);
            _size.z = Mathf.Max(0.01f, _size.z);

            EnsureRuntimeData();

            _depthMinConnection.Validate();
            _depthMaxConnection.Validate();
            _sideLeftConnection.Validate();
            _sideRightConnection.Validate();
        }

        private void EnsureRuntimeData()
        {
            if (_internalPlayer == null)
                _internalPlayer = new List<GameObject>(4);

            if (_boundaries == null)
                _boundaries = new MSBoundary(_size);

            _boundaries.Configure(_size);
            RebuildBoundsCache();

            if (_debugger == null)
                _debugger = new MovementSpaceDebugger();

            if (_depthMinConnection == null)
                _depthMinConnection = new MovementSpaceConnection();

            if (_depthMaxConnection == null)
                _depthMaxConnection = new MovementSpaceConnection();

            if (_sideLeftConnection == null)
                _sideLeftConnection = new MovementSpaceConnection();

            if (_sideRightConnection == null)
                _sideRightConnection = new MovementSpaceConnection();
        }

        private void RebuildBoundsCache()
        {
            RefreshWorldTransformCache(force: true);

            MSBoundary.BoundarySide left = _boundaries.LeftSide;
            MSBoundary.BoundarySide right = _boundaries.RightSide;
            MSBoundary.BoundarySide front = _boundaries.FrontSide;
            MSBoundary.BoundarySide back = _boundaries.BackSide;

            _cachedMin = new Vector3(left.Position.x, float.NegativeInfinity, front.Position.z);
            _cachedMax = new Vector3(right.Position.x, float.PositiveInfinity, back.Position.z);
            _cachedLeftLimit = left.IsLimit;
            _cachedRightLimit = right.IsLimit;
            _cachedFrontLimit = front.IsLimit;
            _cachedBackLimit = back.IsLimit;
            _boundsCacheReady = true;
        }

        /// <summary>
        /// Refreshes only the world-space transform snapshot when this MovementSpace
        /// (or one of its parents, such as a moving elevator cabin) has moved.
        /// Authored local bounds remain baked and are never recalculated here.
        /// Call sites are part of the FixedUpdate movement path.
        /// </summary>
        private void RefreshWorldTransformCache(bool force = false)
        {
            Matrix4x4 currentLocalToWorld = transform.localToWorldMatrix;
            if (!force && _boundsCacheReady && currentLocalToWorld == _cachedLocalToWorld)
                return;

            _cachedLocalToWorld = currentLocalToWorld;
            _cachedWorldToLocal = transform.worldToLocalMatrix;
            _cachedCenterWorld = currentLocalToWorld.MultiplyPoint3x4(_centerPos);
            _cachedWorldRotation = transform.rotation;
        }

        /// <summary>
        /// Runtime transition processing belongs to this MovementSpace, not the
        /// plain C# editor/debug manager.
        /// </summary>
        /// <summary>
        /// Processes one registered pawn on demand, after that pawn's own FSM has
        /// moved its CharacterController. MovementSpace no longer polls every pawn
        /// from its own FixedUpdate.
        /// </summary>
        public void ProcessPlayer(GameObject player)
        {
            RefreshWorldTransformCache();

            if (player == null ||
                !_playerRegistrations.TryGetValue(player, out PlayerRegistration registration))
                return;

            IMovementSpaceParticipant participant = registration.Participant;
            IMovementSpaceRotationReceiver rotationReceiver = registration.RotationReceiver;

            if (participant != null &&
                participant.CurrentMovementSpace != null &&
                participant.CurrentMovementSpace != this)
            {
                UnregisterPlayer(player);
                return;
            }

            if (!TryGetOrBeginTransition(player, rotationReceiver,
                    out MovementSpaceTransitionBlender.BlendResult blendResult))
            {
                if (TryGetDirectConnectionCrossing(player, out MovementSpace directTarget))
                {
                    rotationReceiver?.SetMovementSpaceRotation(directTarget.transform.rotation);
                    UnregisterPlayer(player);
                    participant?.OnMovementSpaceChanged(directTarget);
                    directTarget.RegisterPlayer(player);
                }

                return;
            }

            rotationReceiver?.ApplyMovementSpaceRotation(
                blendResult.Source.transform.rotation,
                blendResult.Target.transform.rotation,
                blendResult.Progress,
                3f,
                Time.fixedDeltaTime);

            if (blendResult.GeometricProgress >= 1f)
            {
                MovementSpace target = blendResult.Target;
                if (target == null)
                    return;

                rotationReceiver?.SetMovementSpaceRotation(target.transform.rotation);
                UnregisterPlayer(player);
                participant?.OnMovementSpaceChanged(target);
                target.RegisterPlayer(player);
            }
        }

        /// <summary>
        /// Registers a pawn explicitly from its Avatar's StartingMovementSpace
        /// or when a configured transition hands ownership to this space.
        /// No trigger collider is required.
        /// </summary>
        public void RegisterPlayer(GameObject player)
        {
            if (player == null)
                return;

            if (_playerOwners.TryGetValue(player, out MovementSpace currentOwner) &&
                currentOwner != null && currentOwner != this)
                return;

            if (_playerRegistrations.ContainsKey(player))
                return;

            IMovementSpaceParticipant participant =
                player.GetComponent(typeof(IMovementSpaceParticipant)) as IMovementSpaceParticipant;

            if (participant != null &&
                participant.CurrentMovementSpace != null &&
                participant.CurrentMovementSpace != this)
                return;

            IMovementSpaceRotationReceiver rotationReceiver =
                player.GetComponent(typeof(IMovementSpaceRotationReceiver)) as IMovementSpaceRotationReceiver;

            _internalPlayer.Add(player);
            _playerRegistrations.Add(player, new PlayerRegistration
            {
                Participant = participant,
                RotationReceiver = rotationReceiver
            });
            _playerOwners[player] = this;

            participant?.OnMovementSpaceChanged(this);
        }

        /// <summary>
        /// Finds a configured outgoing connection crossed by the pawn when no
        /// blend corridor is active. Ownership is transferred only once the pawn
        /// is also inside the target's hard bounds (with its entry side open).
        /// </summary>
        private bool TryGetDirectConnectionCrossing(
            GameObject player,
            out MovementSpace target,
            bool requireTargetBounds = true)
        {
            target = null;
            if (player == null)
                return false;

            Vector3 localPosition = WorldToLocalPointCached(player.transform.position);

            // Match the same deterministic boundary priority used by blend discovery.
            if (TryGetDirectConnectionCrossing(Boundary.DepthMin, localPosition, player.transform.position, requireTargetBounds, out target))
                return true;
            if (TryGetDirectConnectionCrossing(Boundary.DepthMax, localPosition, player.transform.position, requireTargetBounds, out target))
                return true;
            if (TryGetDirectConnectionCrossing(Boundary.SideLeft, localPosition, player.transform.position, requireTargetBounds, out target))
                return true;
            if (TryGetDirectConnectionCrossing(Boundary.SideRight, localPosition, player.transform.position, requireTargetBounds, out target))
                return true;

            return false;
        }

        private bool TryGetDirectConnectionCrossing(
            Boundary boundary,
            Vector3 localPosition,
            Vector3 worldPosition,
            bool requireTargetBounds,
            out MovementSpace target)
        {
            target = null;

            // A hard source boundary is never a traversable connection.
            if (_boundaries.GetSide(boundary).IsLimit ||
                !IsPastBoundary(localPosition, boundary))
                return false;

            MovementSpaceConnection connection = GetConnection(boundary);
            MovementSpace candidate = connection != null ? connection.Target : null;
            if (candidate == null || candidate == this)
                return false;

            // The target entry boundary is temporarily treated as an opening.
            // Its remaining hard bounds must already contain the pawn; otherwise
            // the target's constraints could push the pawn back toward the source.
            if (requireTargetBounds &&
                !candidate.IsInsideHardBounds(worldPosition, connection.TargetEntryBoundary))
                return false;

            target = candidate;
            return true;
        }

        public void UnregisterPlayer(GameObject player)
        {
            if (player == null)
                return;

            _activeTransitions.Remove(player);

            _playerRegistrations.TryGetValue(player, out PlayerRegistration registration);
            _playerRegistrations.Remove(player);

            if (_playerOwners.TryGetValue(player, out MovementSpace owner) && owner == this)
                _playerOwners.Remove(player);

            for (int i = _internalPlayer.Count - 1; i >= 0; i--)
            {
                if (_internalPlayer[i] == player)
                    _internalPlayer.RemoveAt(i);
            }

            if (registration?.Participant != null &&
                registration.Participant.CurrentMovementSpace == this)
                registration.Participant.OnMovementSpaceChanged(null);
        }

        private bool TryGetOrBeginTransition(
            GameObject player,
            IMovementSpaceRotationReceiver rotationReceiver,
            out MovementSpaceTransitionBlender.BlendResult result)
        {
            result = default;

            if (player == null)
                return false;

            Vector3 position = player.transform.position;

            if (_activeTransitions.TryGetValue(player, out ActiveTransition active))
            {
                // Keep evaluating only the boundary selected at transition start.
                // If the player reverses out of the blend corridor, cancel the
                // transition and allow normal boundary discovery again.
                if (active.Target != null &&
                    TryGetBlendRotation(
                        active.SourceBoundary,
                        position,
                        out result,
                        allowPastEnd: true,
                        normalizedAlongBoundary: active.NormalizedAlongBoundary) &&
                    result.Target == active.Target)
                {
                    return true;
                }

                // Reversing past the source-side start cancels this directional
                // transition and restores the source reference orientation.
                // The player remains registered only here; the target cannot
                // acquire ownership until a later completed handoff.
                rotationReceiver?.SetMovementSpaceRotation(transform.rotation);
                _activeTransitions.Remove(player);
            }

            if (!TryGetAnyBlendRotation(position, out result) ||
                result.Target == null ||
                result.Target == this)
                return false;

            active = new ActiveTransition
            {
                SourceBoundary = result.SourceBoundary,
                Target = result.Target,
                NormalizedAlongBoundary = GetBoundaryAlongProgress(result.SourceBoundary, position),
                GeometricProgress = result.GeometricProgress
            };

            _activeTransitions[player] = active;
            return true;
        }

        public MovementSpaceConnection GetConnection(Boundary boundary)
        {
            switch (boundary)
            {
                case Boundary.DepthMin: return _depthMinConnection;
                case Boundary.DepthMax: return _depthMaxConnection;
                case Boundary.SideLeft: return _sideLeftConnection;
                case Boundary.SideRight: return _sideRightConnection;
                default: return null;
            }
        }

        public float GetMovementLength(Boundary boundary)
        {
            return boundary == Boundary.DepthMin || boundary == Boundary.DepthMax
                ? _size.z
                : _size.x;
        }

        public Vector3 GetBoundaryWorldPoint(Boundary boundary)
        {
            return GetBoundaryWorldPoint(boundary, 0.5f);
        }

        /// <summary>
        /// Returns a point on the complete boundary opening.
        /// normalizedAlongBoundary runs from front to back for side boundaries,
        /// and from left to right for depth boundaries.
        /// </summary>
        public Vector3 GetBoundaryWorldPoint(Boundary boundary, float normalizedAlongBoundary)
        {
            RefreshWorldTransformCache();

            MSBoundary.BoundarySide side = _boundaries.GetSide(boundary);
            Vector3 localPoint = _centerPos + side.Position;
            float t = Mathf.Clamp01(normalizedAlongBoundary);

            if (boundary == Boundary.SideLeft || boundary == Boundary.SideRight)
            {
                localPoint.z = _centerPos.z + Mathf.Lerp(
                    _boundaries.FrontSide.Position.z,
                    _boundaries.BackSide.Position.z,
                    t);
            }
            else
            {
                localPoint.x = _centerPos.x + Mathf.Lerp(
                    _boundaries.LeftSide.Position.x,
                    _boundaries.RightSide.Position.x,
                    t);
            }

            return (_boundsCacheReady ? _cachedLocalToWorld : transform.localToWorldMatrix)
                .MultiplyPoint3x4(localPoint);
        }

        /// <summary>
        /// Gets the pawn's normalized position along a boundary's full opening.
        /// Uses the cached world-to-local matrix; no bounds are recalculated.
        /// </summary>
        public float GetBoundaryAlongProgress(Boundary boundary, Vector3 worldPosition)
        {
            Vector3 localPosition = WorldToLocalPointCached(worldPosition);
            float min;
            float max;
            float value;

            if (boundary == Boundary.SideLeft || boundary == Boundary.SideRight)
            {
                min = _centerPos.z + _boundaries.FrontSide.Position.z;
                max = _centerPos.z + _boundaries.BackSide.Position.z;
                value = localPosition.z;
            }
            else
            {
                min = _centerPos.x + _boundaries.LeftSide.Position.x;
                max = _centerPos.x + _boundaries.RightSide.Position.x;
                value = localPosition.x;
            }

            float span = max - min;
            if (Mathf.Abs(span) <= Mathf.Epsilon)
                return 0.5f;

            return Mathf.Clamp01((value - min) / span);
        }

        /// <summary>
        /// Converts a world position using the immutable bounds snapshot.
        /// This avoids asking Transform for a fresh inverse matrix every physics tick.
        /// </summary>
        public Vector3 WorldToLocalPointCached(Vector3 worldPosition)
        {
            if (!_boundsCacheReady)
                RebuildBoundsCache();
            else
                RefreshWorldTransformCache();

            return _cachedWorldToLocal.MultiplyPoint3x4(worldPosition);
        }

        public Vector3 GetInsideDirection(Boundary boundary)
        {
            switch (boundary)
            {
                case Boundary.DepthMin: return transform.forward;
                case Boundary.DepthMax: return -transform.forward;
                case Boundary.SideLeft: return transform.right;
                case Boundary.SideRight: return -transform.right;
                default: return Vector3.zero;
            }
        }

        public float GetDistanceToBoundary(Vector3 localPosition, Boundary boundary)
        {
            Vector3 centered = localPosition - _centerPos;
            MSBoundary.BoundarySide side = _boundaries.GetSide(boundary);

            switch (boundary)
            {
                case Boundary.DepthMin: return centered.z - side.Position.z;
                case Boundary.DepthMax: return side.Position.z - centered.z;
                case Boundary.SideLeft: return centered.x - side.Position.x;
                case Boundary.SideRight: return side.Position.x - centered.x;
                default: return 0f;
            }
        }

        public bool IsPastBoundary(Vector3 localPosition, Boundary boundary)
        {
            Vector3 centered = localPosition - _centerPos;
            MSBoundary.BoundarySide side = _boundaries.GetSide(boundary);

            switch (boundary)
            {
                case Boundary.DepthMin: return centered.z < side.Position.z;
                case Boundary.DepthMax: return centered.z > side.Position.z;
                case Boundary.SideLeft: return centered.x < side.Position.x;
                case Boundary.SideRight: return centered.x > side.Position.x;
                default: return false;
            }
        }

        /// <summary>
        /// Checks only the cached depth limits. Used by side transitions, where
        /// depth is perpendicular to the transition direction and must remain bounded.
        /// </summary>
        public bool IsWithinDepthLimits(Vector3 worldPosition)
        {
            if (!_boundsCacheReady)
                RebuildBoundsCache();
            else
                RefreshWorldTransformCache();

            Vector3 localPosition = _cachedWorldToLocal.MultiplyPoint3x4(worldPosition) - _centerPos;
            const float tolerance = 0.001f;

            if (_cachedFrontLimit && localPosition.z < _cachedMin.z - tolerance) return false;
            if (_cachedBackLimit && localPosition.z > _cachedMax.z + tolerance) return false;

            return true;
        }

        /// <summary>
        /// Returns whether a world position is inside every hard boundary.
        /// Passable connection sides are deliberately ignored.
        /// </summary>
        public bool IsInsideHardBounds(Vector3 worldPosition)
        {
            return IsInsideHardBounds(worldPosition, null);
        }

        /// <summary>
        /// Checks hard bounds while treating the transition entry side as an open passage.
        /// </summary>
        private bool IsInsideHardBounds(Vector3 worldPosition, Boundary? openBoundary)
        {
            if (!_boundsCacheReady)
                RebuildBoundsCache();
            else
                RefreshWorldTransformCache();

            Vector3 localPosition = _cachedWorldToLocal.MultiplyPoint3x4(worldPosition) - _centerPos;
            const float tolerance = 0.001f;

            if (_cachedLeftLimit && openBoundary != Boundary.SideLeft &&
                localPosition.x < _cachedMin.x - tolerance) return false;
            if (_cachedRightLimit && openBoundary != Boundary.SideRight &&
                localPosition.x > _cachedMax.x + tolerance) return false;
            if (_cachedFrontLimit && openBoundary != Boundary.DepthMin &&
                localPosition.z < _cachedMin.z - tolerance) return false;
            if (_cachedBackLimit && openBoundary != Boundary.DepthMax &&
                localPosition.z > _cachedMax.z + tolerance) return false;

            return true;
        }

        /// <summary>
        /// Returns a world-space constrained position. This method does not move a Transform.
        /// The source constraints are bypassed only after a completed blend while
        /// the pawn is entering the target's hard bounds.
        /// </summary>
        public Vector3 BoundaryConstraintCalculation(Vector3 worldPosition, GameObject player)
        {
            if (player != null &&
                _activeTransitions.TryGetValue(player, out ActiveTransition active) &&
                active.Target != null)
            {
                // The transition is a temporary side-scrolling plane between
                // the two authored MovementSpaces. Constrain only its depth axis;
                // never intersect two complete boxes, which can be incompatible
                // when their orientations differ.
                return ConstrainToIntermediatePlane(worldPosition, active);
            }

            return BoundaryConstraintCalculation(worldPosition);
        }

        private Vector3 ConstrainToIntermediatePlane(
            Vector3 worldPosition,
            ActiveTransition active)
        {
            MovementSpace target = active.Target;
            if (target == null)
                return worldPosition;

            target.RefreshWorldTransformCache();

            if (!TryGetBlendRotation(
                    active.SourceBoundary,
                    worldPosition,
                    out MovementSpaceTransitionBlender.BlendResult corridor,
                    allowPastEnd: true,
                    normalizedAlongBoundary: active.NormalizedAlongBoundary) ||
                corridor.Target != target)
            {
                return ConstrainToBounds(worldPosition, active.SourceBoundary);
            }

            Vector3 startPoint = corridor.WorldStart;
            Vector3 corner = corridor.WorldCorner;
            Vector3 endPoint = corridor.WorldEnd;
            startPoint.y = 0f;
            corner.y = 0f;
            endPoint.y = 0f;

            Vector3 sourceTravel = (corner - startPoint).normalized;
            Vector3 targetTravel = (endPoint - corner).normalized;
            if (sourceTravel.sqrMagnitude <= 0.0001f ||
                targetTravel.sqrMagnitude <= 0.0001f)
                return worldPosition;

            float firstLength = Vector3.Distance(startPoint, corner);
            float secondLength = Vector3.Distance(corner, endPoint);
            float totalLength = firstLength + secondLength;
            if (totalLength <= 0.0001f)
                return worldPosition;

            Vector3 flatPosition = worldPosition;
            flatPosition.y = 0f;

            float firstAlong = Mathf.Clamp(
                Vector3.Dot(flatPosition - startPoint, sourceTravel),
                0f,
                firstLength);
            Vector3 firstPoint = startPoint + sourceTravel * firstAlong;
            // float firstError = (flatPosition - firstPoint).sqrMagnitude; // Unused ?

            float secondAlong = Mathf.Clamp(
                Vector3.Dot(flatPosition - corner, targetTravel),
                0f,
                secondLength);
            Vector3 secondPoint = corner + targetTravel * secondAlong;
            // float secondError = (flatPosition - secondPoint).sqrMagnitude; // Unused ?

            // Switch the active cross-section at the actual corner plane.
            // Choosing the Euclidean-nearest leg creates a diagonal bisector:
            // near the outside elbow, the source leg can remain selected well
            // after the pawn has crossed the corner, extending its depth limits
            // into the target leg (and vice versa). The signed coordinate along
            // the outgoing leg gives the transition a finite, deterministic
            // handoff at the corner instead of that overlapping region.
            float secondAlongFromCorner = Vector3.Dot(flatPosition - corner, targetTravel);
            bool useSecondLeg = secondAlongFromCorner >= 0f;
            Vector3 pathPoint = useSecondLeg ? secondPoint : firstPoint;
            Vector3 pathTangent = useSecondLeg ? targetTravel : sourceTravel;

            bool sourceSideEntry =
                active.SourceBoundary == Boundary.SideLeft ||
                active.SourceBoundary == Boundary.SideRight;
            bool targetSideEntry =
                corridor.TargetBoundary == Boundary.SideLeft ||
                corridor.TargetBoundary == Boundary.SideRight;

            Vector3 sourceAxis = sourceSideEntry
                ? _cachedWorldRotation * Vector3.forward
                : _cachedWorldRotation * Vector3.right;
            Vector3 targetAxis = targetSideEntry
                ? target._cachedWorldRotation * Vector3.forward
                : target._cachedWorldRotation * Vector3.right;

            MSBoundary.BoundarySide sourceMin = sourceSideEntry
                ? _boundaries.FrontSide
                : _boundaries.LeftSide;
            MSBoundary.BoundarySide sourceMax = sourceSideEntry
                ? _boundaries.BackSide
                : _boundaries.RightSide;
            MSBoundary.BoundarySide targetMin = targetSideEntry
                ? target._boundaries.FrontSide
                : target._boundaries.LeftSide;
            MSBoundary.BoundarySide targetMax = targetSideEntry
                ? target._boundaries.BackSide
                : target._boundaries.RightSide;

            Vector3 sourceMinPlane = _cachedCenterWorld + sourceAxis *
                (sourceSideEntry ? sourceMin.Position.z : sourceMin.Position.x);
            Vector3 sourceMaxPlane = _cachedCenterWorld + sourceAxis *
                (sourceSideEntry ? sourceMax.Position.z : sourceMax.Position.x);
            Vector3 targetMinPlane = target._cachedCenterWorld + targetAxis *
                (targetSideEntry ? targetMin.Position.z : targetMin.Position.x);
            Vector3 targetMaxPlane = target._cachedCenterWorld + targetAxis *
                (targetSideEntry ? targetMax.Position.z : targetMax.Position.x);

            bool targetAxisFlipped = Vector3.Dot(sourceAxis, targetAxis) < 0f;
            bool targetMinLimit = targetMin.IsLimit;
            bool targetMaxLimit = targetMax.IsLimit;

            if (targetAxisFlipped)
            {
                Vector3 planeSwap = targetMinPlane;
                targetMinPlane = targetMaxPlane;
                targetMaxPlane = planeSwap;

                bool limitSwap = targetMinLimit;
                targetMinLimit = targetMaxLimit;
                targetMaxLimit = limitSwap;
            }

            // Keep each MovementSpace's own depth limits on its corresponding
            // orthogonal leg. Interpolating the two cross-sections along the
            // diagonal between spaces can close the passage at the outside elbow.
            Vector3 minPlane = useSecondLeg ? targetMinPlane : sourceMinPlane;
            Vector3 maxPlane = useSecondLeg ? targetMaxPlane : sourceMaxPlane;
            bool minIsLimit = useSecondLeg ? targetMinLimit : sourceMin.IsLimit;
            bool maxIsLimit = useSecondLeg ? targetMaxLimit : sourceMax.IsLimit;

            Vector3 depthAxis = useSecondLeg ? targetAxis : sourceAxis;
            Vector3 segmentNormal = new Vector3(-pathTangent.z, 0f, pathTangent.x);
            if (Vector3.Dot(depthAxis, segmentNormal) < 0f)
                depthAxis = -depthAxis;

            Vector3 minOffset = minPlane - pathPoint;
            Vector3 maxOffset = maxPlane - pathPoint;
            minOffset.y = 0f;
            maxOffset.y = 0f;

            float minDepth = Vector3.Dot(minOffset, depthAxis);
            float maxDepth = Vector3.Dot(maxOffset, depthAxis);

            if (minDepth > maxDepth)
            {
                float swap = minDepth;
                minDepth = maxDepth;
                maxDepth = swap;

                bool limitSwap = minIsLimit;
                minIsLimit = maxIsLimit;
                maxIsLimit = limitSwap;
            }

            Vector3 positionOffset = flatPosition - pathPoint;
            float depth = Vector3.Dot(positionOffset, depthAxis);

            if (minIsLimit)
                depth = Mathf.Max(depth, minDepth);
            if (maxIsLimit)
                depth = Mathf.Min(depth, maxDepth);

            Vector3 constrainedPosition = pathPoint + depthAxis * depth;
            constrainedPosition.y = worldPosition.y;
            return constrainedPosition;
        }

        private Vector3 ConstrainToBounds(Vector3 worldPosition, Boundary? openBoundary)
        {
            if (!_boundsCacheReady)
                RebuildBoundsCache();
            else
                RefreshWorldTransformCache();

            Vector3 localPosition = _cachedWorldToLocal.MultiplyPoint3x4(worldPosition) - _centerPos;

            if (_cachedLeftLimit && openBoundary != Boundary.SideLeft)
                localPosition.x = Mathf.Max(localPosition.x, _cachedMin.x);
            if (_cachedRightLimit && openBoundary != Boundary.SideRight)
                localPosition.x = Mathf.Min(localPosition.x, _cachedMax.x);
            if (_cachedFrontLimit && openBoundary != Boundary.DepthMin)
                localPosition.z = Mathf.Max(localPosition.z, _cachedMin.z);
            if (_cachedBackLimit && openBoundary != Boundary.DepthMax)
                localPosition.z = Mathf.Min(localPosition.z, _cachedMax.z);

            return _cachedLocalToWorld.MultiplyPoint3x4(localPosition + _centerPos);
        }

        // Unused ?
        /* private Boundary GetOppositeBoundary(Boundary boundary)
        {
            switch (boundary)
            {
                case Boundary.DepthMin: return Boundary.DepthMax;
                case Boundary.DepthMax: return Boundary.DepthMin;
                case Boundary.SideLeft: return Boundary.SideRight;
                case Boundary.SideRight: return Boundary.SideLeft;
                default: return boundary;
            }
        } */

        /// <summary>
        /// Returns a world-space constrained position. This method does not move a Transform.
        /// </summary>
        public Vector3 BoundaryConstraintCalculation(Vector3 worldPosition)
        {
            if (!_boundsCacheReady)
                RebuildBoundsCache();
            else
                RefreshWorldTransformCache();

            Vector3 localPosition = _cachedWorldToLocal.MultiplyPoint3x4(worldPosition) - _centerPos;

            if (_cachedLeftLimit) localPosition.x = Mathf.Max(localPosition.x, _cachedMin.x);
            if (_cachedRightLimit) localPosition.x = Mathf.Min(localPosition.x, _cachedMax.x);
            if (_cachedFrontLimit) localPosition.z = Mathf.Max(localPosition.z, _cachedMin.z);
            if (_cachedBackLimit) localPosition.z = Mathf.Min(localPosition.z, _cachedMax.z);

            return _cachedLocalToWorld.MultiplyPoint3x4(localPosition + _centerPos);
        }

        /// <summary>
        /// Returns the transition rotation for a position if it lies inside a configured blend.
        /// </summary>
        public bool TryGetBlendRotation(
            Boundary sourceBoundary,
            Vector3 worldPosition,
            out MovementSpaceTransitionBlender.BlendResult result,
            bool allowPastEnd = false,
            float normalizedAlongBoundary = -1f)
        {
            RefreshWorldTransformCache();

            MovementSpace target = GetConnection(sourceBoundary)?.Target;
            if (target != null)
                target.RefreshWorldTransformCache();

            return _transitionBlender.BlendingCalculation(
                this,
                sourceBoundary,
                worldPosition,
                out result,
                allowPastEnd,
                normalizedAlongBoundary);
        }

        /// <summary>
        /// Evaluates the transition currently owned by this MovementSpace for a player.
        /// Unlike fresh discovery, this keeps the original boundary and along-boundary
        /// coordinate and remains valid through the target endpoint until ownership handoff.
        /// </summary>
        public bool TryGetActiveBlendRotation(
            GameObject player,
            out MovementSpaceTransitionBlender.BlendResult result)
        {
            result = default;

            if (player == null ||
                !_activeTransitions.TryGetValue(player, out ActiveTransition active) ||
                active == null ||
                active.Target == null)
                return false;

            return TryGetBlendRotation(
                       active.SourceBoundary,
                       player.transform.position,
                       out result,
                       allowPastEnd: true,
                       normalizedAlongBoundary: active.NormalizedAlongBoundary) &&
                   result.Target == active.Target;
        }

        public bool TryGetBlendCorridorPath(
            Boundary sourceBoundary,
            out Vector3[] points)
        {
            return _transitionBlender.TryGetCorridorPath(this, sourceBoundary, out points);
        }

        public bool TryGetAnyBlendRotation(
            Vector3 worldPosition,
            out MovementSpaceTransitionBlender.BlendResult result)
        {
            if (!_boundaries.FrontSide.IsLimit &&
                TryGetBlendRotation(Boundary.DepthMin, worldPosition, out result))
                return true;

            if (!_boundaries.BackSide.IsLimit &&
                TryGetBlendRotation(Boundary.DepthMax, worldPosition, out result))
                return true;

            if (!_boundaries.LeftSide.IsLimit &&
                TryGetBlendRotation(Boundary.SideLeft, worldPosition, out result))
                return true;

            if (!_boundaries.RightSide.IsLimit &&
                TryGetBlendRotation(Boundary.SideRight, worldPosition, out result))
                return true;

            result = default;
            return false;
        }

    }
}
