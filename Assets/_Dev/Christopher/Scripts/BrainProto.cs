using System;
using System.Collections.Generic;
using _Old.BPM_System;
using SynthOfRage.Scripts.Gameplay.Interfaces;
using SynthOfRage.Scripts.Utilities;
using UnityEngine;
using UnityEngine.AI;

namespace _Dev.Christopher.Scripts
{
    [RequireComponent(typeof(NavMeshAgent))]
    [RequireComponent(typeof(CharacterController))]
    public class BrainProto : MonoBehaviour, IDamageable
    {
        private static readonly int _move = Animator.StringToHash("Move");
        private static readonly int _hurt = Animator.StringToHash("Hurt");
        private static readonly int _death = Animator.StringToHash("Death");
        private static readonly int _lightAttack01 = Animator.StringToHash("LightAttack01");
        private static readonly int _lightAttack02 = Animator.StringToHash("LightAttack02");

        private enum AttackState { Chase, WaitingForBeat, Attacking, Cooldown }

        [Header("Health")]
        [SerializeField, Min(1)] private int _maxHP = 100;
        [SerializeField, Min(0f)] private float _deathAnimationDuration = 1f;
        public int MaxHP => _maxHP;
        public int HP { get; private set; }

        [Header("Damage Flicker")]
        [SerializeField] private Color _damageColor = Color.red;
        [SerializeField, Min(0f)] private float _damageFlickerDuration = 0.3f;
        [SerializeField, Min(0.01f)] private float _damageFlickerInterval = 0.05f;

        private float _damageFlickerTimer;
        private float _damageFlickerNextToggle;
        private bool _damageFlickerVisible;

        [Header("Target")]
        [SerializeField, Min(0f)] private float _attackRange = 2f;
        [SerializeField, Min(0f)] private float _chaseResumeRange = 2.5f;

        [Header("Rhythm - Enemy Attacks")]
        [SerializeField] private bool _useRhythm = true;
        [SerializeField] private bool _enableBeatSnapping = true;
        [Tooltip("1 = one beat, 0.5 = half-beat, 2 = every two beats.")]
        [SerializeField, Min(0.01f)] private float _snapEveryBeats = 1f;
        [Tooltip("When enabled, frame 10 of the attack lands on the beat grid.")]
        [SerializeField] private bool _snapToFirstHit = true;
        [SerializeField, Min(0.1f)] private float _attackDurationBeats = 2f;
        [Tooltip("Additional recovery time, after the complete attack animation.")]
        [SerializeField, Min(0f)] private float _attackCooldownBeats = 1f;
        [SerializeField, Min(1f)] private float _fallbackBPM = 87f;

        [Header("Rhythm - Hit Confirm Combo")]
        [Tooltip("When LightAttack01 hits the player, automatically chain into LightAttack02.")]
        [SerializeField] private bool _enableHitConfirmCombo = true;
        [Tooltip("Follow-up attack waits for the next grid step (0.5 = half-beat).")]
        [SerializeField, Min(0.01f)] private float _comboEveryBeats = 0.5f;
        [Tooltip("When checked, the target must still be inside Chase Resume Range for the combo to trigger.")]
        [SerializeField] private bool _requireComboRange;

        [Header("Rhythm - Animator")]
        [SerializeField] private bool _syncAttackAnimationSpeed = true;
        [SerializeField] private string _attackSpeedParameter = "AttackSpeed";
        [SerializeField, Min(1)] private int _attackClipFrames = 60;
        [SerializeField, Min(1f)] private float _attackClipFPS = 60f;
        [SerializeField] private Color _attackColor = Color.green;
        [Tooltip("Visual window: attacks are 60 frames; both start at frame 10.")]
        [SerializeField, Range(0, 60)] private int _hitStartFrame = 10;
        [SerializeField, Range(0, 60)] private int _hitEndFrame01 = 25;
        [SerializeField, Range(0, 60)] private int _hitEndFrame02 = 30;

        [Header("References")]
        [SerializeField] private SpriteRenderer _spriteRenderer;
        [SerializeField] private Animator _animator;
        [SerializeField] private Transform _rotationRoot;

        private Quaternion _rotationRootInitialLocalRotation;

        [Header("Simulation Physics")]
        [Tooltip("Maximum distance used to reconnect the NavMeshAgent to the NavMesh after landing.")]
        [SerializeField, Min(0.1f)] private float _navMeshAttachDistance = 2f;

        [Header("Debug")]
        [SerializeField] private bool _debugEnabled;

        private NavMeshAgent _agent;
        private CharacterController _characterController;
        private Transform _player;
        private float _verticalVelocity;
        private Color _originalColor;
        private AttackState _state;
        private double _scheduledAttackBeat;
        private double _attackStartBeat;
        private double _attackFinishBeat;
        private double _cooldownFinishBeat;
        private float _nextPlayerSearchTime;
        private bool _ownsNavStop;
        private bool _currentAttackIsFirst;
        private bool _comboQueued;
        private double _comboScheduledBeat;
        private readonly List<HurtboxEvent> _ownedHurtboxes = new();
        private bool _showAttackColor;
        private bool _warnedSpeedParameter;
        private int _lastHitEndFrame;

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _characterController = GetComponent<CharacterController>();

            // CharacterController owns the transform. NavMeshAgent provides
            // horizontal path movement, while SimPhysics owns vertical movement.
            if (_agent)
                _agent.updatePosition = false;

            HP = Mathf.Max(1, _maxHP);
            if (!_animator) _animator = GetComponentInChildren<Animator>(true);
            if (!_spriteRenderer) _spriteRenderer = GetComponentInChildren<SpriteRenderer>(true);
            if (!_rotationRoot)
            {
                Transform[] children = GetComponentsInChildren<Transform>(true);
                foreach (Transform child in children)
                {
                    if (child.name == "RotationRoot")
                    {
                        _rotationRoot = child;
                        break;
                    }
                }
            }

            if (_rotationRoot)
                _rotationRootInitialLocalRotation = _rotationRoot.localRotation;
            else
                Debug.LogWarning("[BrainProto] RotationRoot was not assigned or found in the hierarchy.", this);

            if (_spriteRenderer) _originalColor = _spriteRenderer.color;
            // Hurtbox Collider is driven ONLY by the Animator animation curves.
        }

        /// <summary>
        /// Receives damage through the shared IDamageable contract.
        /// </summary>
        public void Hit(int amount)
        {
            if (amount <= 0 || HP <= 0)
                return;

            HP = Mathf.Max(0, HP - amount);
            Log($"Received {amount} damage. HP: {HP}/{MaxHP}");

            if (HP > 0)
            {
                StartDamageFlicker();

                if (_animator)
                {
                    _animator.ResetTrigger(_hurt);
                    _animator.SetTrigger(_hurt);
                }

                return;
            }

            StopDamageFlicker();
            Log("Health depleted. Playing Death animation.");

            // Stop gameplay logic and navigation while the death animation plays.
            if (_agent && _agent.enabled && _agent.isOnNavMesh)
            {
                _agent.isStopped = true;
                _agent.ResetPath();
            }

            if (_animator)
            {
                _animator.ResetTrigger(_hurt);
                _animator.ResetTrigger(_death);
                _animator.SetTrigger(_death);
            }

            enabled = false;

            // Keep the GameObject alive long enough for the Death animation to play.
            Destroy(gameObject, _deathAnimationDuration);
        }

        private void OnEnable()
        {
            _state = AttackState.Chase;
            _ownsNavStop = false;
            _currentAttackIsFirst = false;
            _comboQueued = false;
            _ownedHurtboxes.Clear();
            GetComponentsInChildren(true, _ownedHurtboxes);
            foreach (HurtboxEvent hurtbox in _ownedHurtboxes)
                if (hurtbox) hurtbox.OnHitConfirmed += HandleAttackHitConfirmed;
            UpdateAttackAnimationSpeed();
            _nextPlayerSearchTime = 0f;
            _showAttackColor = false;
            _damageFlickerTimer = 0f;
            _damageFlickerVisible = false;
            if (_spriteRenderer) _spriteRenderer.color = _originalColor;
        }

        private bool RhythmReady()
        {
            RhythmManager rhythm = RhythmManager.Instance;
            return _useRhythm && rhythm && rhythm.IsReady;
        }

        private bool WaitingForMusic()
        {
            RhythmManager rhythm = RhythmManager.Instance;
            return _useRhythm && rhythm && !rhythm.IsReady;
        }

        private double BeatNow()
        {
            return RhythmReady()
                ? RhythmManager.Instance.CurrentBeat
                : Time.timeAsDouble * _fallbackBPM / 60.0;
        }

        private void LateUpdate()
        {
            UpdateRotationRootFacing();
        }

        /// <summary>
        /// Rotates the dedicated RotationRoot 180 degrees around local Y
        /// whenever the sprite is flipped horizontally.
        /// </summary>
        private void UpdateRotationRootFacing()
        {
            if (!_spriteRenderer || !_rotationRoot)
                return;

            _rotationRoot.localRotation = _rotationRootInitialLocalRotation *
                (_spriteRenderer.flipX ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity);
        }

        private void Update()
        {
            UpdateDamageFlicker();
            UpdatePhysicalMovement();

            if (!_player && Time.time >= _nextPlayerSearchTime)
            {
                GameObject player = GameObject.FindGameObjectWithTag("Player");
                _player = player ? player.transform : null;
                _nextPlayerSearchTime = Time.time + 0.5f;
            }

            if (!_agent || !_agent.enabled || !_agent.isOnNavMesh) return;

            if (!_player)
            {
                _state = AttackState.Chase;
                SetAttackColor(false);
                SetMovementAnimation(false);
                StopOwnNavigation();
                return;
            }

            double now = BeatNow();
            float distance = Vector3.ProjectOnPlane(_player.position - transform.position, Vector3.up).magnitude;
            float leaveRange = Mathf.Max(_attackRange, _chaseResumeRange);

            switch (_state)
            {
                case AttackState.Chase:
                    Debug.Log("Chase");
                    if (_agent.isStopped && !_ownsNavStop)
                    {
                        SetMovementAnimation(false); // External stun / stop owns the agent.
                        return;
                    }

                    if (_ownsNavStop) ReleaseOwnNavigation();
                    if (distance <= _attackRange && now >= _cooldownFinishBeat && !WaitingForMusic())
                    {
                        WaitForNextAttackBeat(now);
                        return;
                    }

                    _agent.stoppingDistance = _attackRange;
                    if (!_agent.isStopped) _agent.SetDestination(_player.position);
                    SetMovementAnimation(!_agent.isStopped && distance > _attackRange);
                    break;

                case AttackState.WaitingForBeat:
                    Debug.Log("WaitingForBeat");
                    if (distance > leaveRange)
                    {
                        CancelWaiting();
                        return;
                    }

                    if (!_ownsNavStop && _agent.isStopped)
                    {
                        CancelWaiting(); // Some other component (stun) stopped movement.
                        return;
                    }

                    if (WaitingForMusic()) return;
                    if (now + 1e-6 >= _scheduledAttackBeat) BeginAttack(now);
                    break;

                case AttackState.Attacking:
                    Debug.Log("Attacking");
                    // A landed first hit can start attack 02 on the next half-beat,
                    // even though the normal attack/cooldown period has not expired.
                    if (_comboQueued && now + 1e-6 >= _comboScheduledBeat &&
                        !WaitingForMusic() && _player &&
                        (!_requireComboRange || distance <= leaveRange))
                    {
                        BeginAttack(now, true);
                        return;
                    }

                    SetAttackColor(IsInsideHitWindow(now));
                    if (now + 1e-6 >= _attackFinishBeat)
                    {
                        SetAttackColor(false);
                        _state = AttackState.Cooldown;
                        _comboQueued = false;
                        ReleaseOwnNavigation();
                        Log("Attack ended. Cooldown started.");
                    }
                    break;

                case AttackState.Cooldown:
                    Debug.Log("Cooldown");
                    if (now >= _cooldownFinishBeat)
                    {
                        _state = AttackState.Chase;
                        if (distance <= _attackRange && !WaitingForMusic()) WaitForNextAttackBeat(now);
                    }
                    else if (distance > _attackRange)
                    {
                        // Chasing during recovery is OK; the cooldown gate is preserved.
                        ReleaseOwnNavigation();
                        _agent.stoppingDistance = _attackRange;
                        if (!_agent.isStopped) _agent.SetDestination(_player.position);
                        SetMovementAnimation(!_agent.isStopped);
                    }
                    else
                    {
                        StopOwnNavigation();
                        SetMovementAnimation(false);
                    }
                    break;
            }
        }

        /// <summary>
        /// Applies shared SimPhysics gravity and moves the CharacterController.
        /// The NavMeshAgent remains responsible for horizontal pathfinding only.
        /// This also runs while the agent is not yet attached to a NavMesh,
        /// allowing enemies spawned above the terrain to fall before chasing.
        /// </summary>
        private void UpdatePhysicalMovement()
        {
            if (!_characterController || !_characterController.enabled)
                return;

            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f)
                return;

            _verticalVelocity = SimPhysics.ApplyGravity(
                _verticalVelocity,
                _characterController.isGrounded,
                deltaTime);

            Vector3 displacement = Vector3.up * (_verticalVelocity * deltaTime);

            // With updatePosition disabled, nextPosition contains the NavMesh
            // movement delta. Apply it through the CharacterController so
            // horizontal navigation and vertical gravity share collision handling.
            if (_agent && _agent.enabled && _agent.isOnNavMesh)
            {
                Vector3 navigationDisplacement =
                    _agent.nextPosition - transform.position;

                navigationDisplacement.y = 0f;
                displacement += navigationDisplacement;
            }

            _characterController.Move(displacement);

            if (!_agent || !_agent.enabled)
                return;

            if (_agent.isOnNavMesh)
            {
                // Keep the NavMesh simulation aligned with the collision-resolved
                // CharacterController position.
                _agent.nextPosition = transform.position;
                return;
            }

            // An enemy spawned above the NavMesh is allowed to fall first.
            // Reconnect navigation only after the CharacterController lands.
            if (_characterController.isGrounded &&
                NavMesh.SamplePosition(
                    transform.position,
                    out NavMeshHit hit,
                    _navMeshAttachDistance,
                    _agent.areaMask))
            {
                _agent.Warp(hit.position);
                _agent.nextPosition = transform.position;
                Log($"Landed and reconnected to NavMesh at {hit.position}.");
            }
        }

        private void WaitForNextAttackBeat(double now)
        {
            double impactOffset = _snapToFirstHit
                ? (double)_hitStartFrame / _attackClipFrames * _attackDurationBeats
                : 0.0;
            _scheduledAttackBeat = _enableBeatSnapping && RhythmReady()
                ? RhythmManager.QuantizeBeat(now + impactOffset, _snapEveryBeats) - impactOffset
                : now;

            _state = AttackState.WaitingForBeat;
            StopOwnNavigation();
            SetMovementAnimation(false);
            Log($"Attack planned for beat {_scheduledAttackBeat:F3}");
        }

        private void BeginAttack(double now, bool combo = false)
        {
            _state = AttackState.Attacking;
            _currentAttackIsFirst = !combo;
            _comboQueued = false;
            _attackStartBeat = now;
            _attackFinishBeat = now + _attackDurationBeats;
            _cooldownFinishBeat = _attackFinishBeat + _attackCooldownBeats;
            _lastHitEndFrame = combo ? _hitEndFrame02 : _hitEndFrame01;

            SetAttackColor(false);
            StopOwnNavigation();
            UpdateAttackAnimationSpeed();
            if (_animator)
            {
                _animator.SetBool(_move, false);
                _animator.ResetTrigger(_lightAttack01);
                _animator.ResetTrigger(_lightAttack02);
                _animator.SetTrigger(combo ? _lightAttack02 : _lightAttack01);
            }

            Log($"{(combo ? "LightAttack02 (confirmed combo)" : "LightAttack01")} triggered at beat {now:F3}");
        }

        private void HandleAttackHitConfirmed(GameObject target)
        {
            if (!_enableHitConfirmCombo || _state != AttackState.Attacking ||
                !_currentAttackIsFirst || _comboQueued || !_player ||
                !target || target.transform != _player) return;

            double now = BeatNow();
            if (now > _attackFinishBeat + 0.05) return;

            double step = Math.Max(0.01, _comboEveryBeats);
            // Strictly after the hit, so one attack cannot instantly restart on the same beat.
            _comboScheduledBeat = (Math.Floor(now / step + 1e-6) + 1.0) * step;
            _comboQueued = true;
            Log($"Confirmed hit on {target.name}; LightAttack02 planned for beat {_comboScheduledBeat:F3}");
        }

        private bool IsInsideHitWindow(double now)
        {
            double progress = (now - _attackStartBeat) / Math.Max(0.001, _attackDurationBeats);
            return progress >= (double)_hitStartFrame / _attackClipFrames &&
                   progress < (double)_lastHitEndFrame / _attackClipFrames;
        }

        private void CancelWaiting()
        {
            _state = AttackState.Chase;
            _comboQueued = false;
            ReleaseOwnNavigation();
            SetAttackColor(false);
        }

        private void StopOwnNavigation()
        {
            if (!_agent || !_agent.enabled || !_agent.isOnNavMesh) return;
            if (_agent.isStopped) return; // Do not claim someone else's stop.
            _agent.isStopped = true;
            _ownsNavStop = true;
            _agent.ResetPath();
        }

        private void ReleaseOwnNavigation()
        {
            if (!_ownsNavStop) return;
            _ownsNavStop = false;
            if (_agent && _agent.enabled && _agent.isOnNavMesh)
                _agent.isStopped = false;
        }

        private void UpdateAttackAnimationSpeed()
        {
            if (!_animator) return;
            bool found = false;
            foreach (AnimatorControllerParameter parameter in _animator.parameters)
                if (parameter.name == _attackSpeedParameter && parameter.type == AnimatorControllerParameterType.Float)
                    found = true;

            if (!found)
            {
                if (!_warnedSpeedParameter)
                {
                    Debug.LogWarning($"[BrainProto] Create the Animator float '{_attackSpeedParameter}' and bind it as a Speed Multiplier on both attack states.", this);
                    _warnedSpeedParameter = true;
                }
                return;
            }

            double beatSeconds = RhythmReady() ? RhythmManager.Instance.SecondsPerBeat : 60.0 / _fallbackBPM;
            float nativeSeconds = _attackClipFrames / _attackClipFPS;
            float speed = _syncAttackAnimationSpeed
                ? (float)(nativeSeconds / (Math.Max(0.1, _attackDurationBeats) * beatSeconds))
                : 1f;
            _animator.SetFloat(_attackSpeedParameter, Mathf.Max(0.05f, speed));
        }

        private void StartDamageFlicker()
        {
            if (!_spriteRenderer || _damageFlickerDuration <= 0f)
                return;

            // Restart the feedback when another hit lands during the current flicker.
            _damageFlickerTimer = _damageFlickerDuration;
            _damageFlickerNextToggle = Time.time;
            _damageFlickerVisible = false;
            UpdateSpriteColor();
        }

        private void UpdateDamageFlicker()
        {
            if (_damageFlickerTimer <= 0f)
                return;

            _damageFlickerTimer -= Time.deltaTime;

            if (Time.time >= _damageFlickerNextToggle)
            {
                _damageFlickerVisible = !_damageFlickerVisible;
                _damageFlickerNextToggle = Time.time + _damageFlickerInterval;
            }

            if (_damageFlickerTimer <= 0f)
            {
                _damageFlickerTimer = 0f;
                _damageFlickerVisible = false;
            }

            UpdateSpriteColor();
        }

        private void StopDamageFlicker()
        {
            _damageFlickerTimer = 0f;
            _damageFlickerVisible = false;
            UpdateSpriteColor();
        }

        private void UpdateSpriteColor()
        {
            if (!_spriteRenderer)
                return;

            // Damage feedback takes priority over the green attack tint.
            _spriteRenderer.color = _damageFlickerVisible
                ? _damageColor
                : (_showAttackColor ? _attackColor : _originalColor);
        }

        private void SetAttackColor(bool active)
        {
            if (_showAttackColor == active)
                return;

            _showAttackColor = active;
            UpdateSpriteColor();
        }

        private void SetMovementAnimation(bool moving)
        {
            if (_animator) _animator.SetBool(_move, moving);
        }

        private void Log(string message)
        {
            if (_debugEnabled) Debug.Log($"[BrainProto] {message}", this);
        }

        private void OnDisable()
        {
            foreach (HurtboxEvent hurtbox in _ownedHurtboxes)
                if (hurtbox) hurtbox.OnHitConfirmed -= HandleAttackHitConfirmed;
            _ownedHurtboxes.Clear();
            _comboQueued = false;
            StopDamageFlicker();
            SetAttackColor(false);
            ReleaseOwnNavigation();
            SetMovementAnimation(false);
        }

        private void OnValidate()
        {
            _maxHP = Mathf.Max(1, _maxHP);
            _attackRange = Mathf.Max(0f, _attackRange);
            _chaseResumeRange = Mathf.Max(_attackRange, _chaseResumeRange);
            _snapEveryBeats = Mathf.Max(0.01f, _snapEveryBeats);
            _comboEveryBeats = Mathf.Max(0.01f, _comboEveryBeats);
            _attackDurationBeats = Mathf.Max(0.1f, _attackDurationBeats);
            _attackClipFPS = Mathf.Max(1f, _attackClipFPS);
            _fallbackBPM = Mathf.Max(1f, _fallbackBPM);
            _navMeshAttachDistance = Mathf.Max(0.1f, _navMeshAttachDistance);
            _deathAnimationDuration = Mathf.Max(0f, _deathAnimationDuration);
            _hitEndFrame01 = Mathf.Max(_hitStartFrame, _hitEndFrame01);
            _hitEndFrame02 = Mathf.Max(_hitStartFrame, _hitEndFrame02);
        }
    }
}
