using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace SynthOfRage.Scripts.Gameplay.Common.Modules
{
    // TODO: Rework the class to be simpler and self-contain
    /// <summary>
    /// Simple module that represents and manages the health of any unit.
    /// Raises events when health changes and when the unit reaches zero HP.
    /// </summary>
    [DisallowMultipleComponent]
    public class HealthModule : MonoBehaviour
    {
        [Header("Health")]
        [SerializeField, Min(1)] private int _maxHP = 100;
        private int _hp;

        [Header("Hit Reaction")]
        [SerializeField] private CharacterController _controller;
        [SerializeField] private SpriteRenderer _spriteRenderer;

        [Header("UI")]
        [SerializeField] private Slider _healthBar;

        private Color _originalColor = Color.white;
        private Coroutine _reactionCoroutine;
        private bool _isStunned;

        public event Action<int, int> OnHealthChanged;
        public event Action OnEmptyHealth;
        public event Action<int> OnDamageTaken;
        public event Action<bool> OnStunChanged;
        public event Action OnDeath;

        /// <summary>
        /// True only during active frames of a player attack, or while explicitly
        /// enabled by another gameplay system.
        /// </summary>
        public bool IsAttackInvincible { get; private set; }

        public bool IsStunned => _isStunned;

        public int MaxHP
        {
            get => _maxHP;
            set
            {
                int newMaxHP = Mathf.Max(1, value);
                if (_maxHP == newMaxHP)
                    return;

                _maxHP = newMaxHP;

                if (_hp > _maxHP)
                    HP = _maxHP;

                RefreshHealthBar();
            }
        }

        public int HP
        {
            get => _hp;
            set
            {
                int newHP = Mathf.Clamp(value, 0, MaxHP);
                if (_hp == newHP)
                    return;

                int previousHP = _hp;
                _hp = newHP;

                RefreshHealthBar();
                OnHealthChanged?.Invoke(previousHP, _hp);

                if (_hp < previousHP)
                {
                    int damageTaken = previousHP - _hp;
                    OnDamageTaken?.Invoke(damageTaken);

                    UnityEngine.Debug.Log(
                        $"[HealthModule] {name} took {damageTaken} damage. HP: {_hp}/{MaxHP}",
                        this);
                }

                // Both death events are transition events: they fire once when
                // HP crosses from a positive value to zero, regardless of API.
                if (previousHP > 0 && _hp == 0)
                {
                    SetAttackInvincibility(false);
                    StopReaction();
                    OnEmptyHealth?.Invoke();
                    OnDeath?.Invoke();

                    // The owning player is removed after death callbacks have run.
                    Destroy(gameObject);
                }
            }
        }

        private void Awake()
        {
            _maxHP = Mathf.Max(1, _maxHP);
            _hp = _maxHP;

            if (!_controller)
                _controller = GetComponent<CharacterController>();

            if (!_spriteRenderer)
                _spriteRenderer = GetComponentInChildren<SpriteRenderer>(true);


            if (_spriteRenderer)
                _originalColor = _spriteRenderer.color;

            RefreshHealthBar();
        }

        /// <summary>
        /// Applies direct damage without starting a legacy PlayerMovement hit reaction.
        /// Returns the actual amount of HP removed.
        /// </summary>
        public int TakeDamage(int amount)
        {
            if (amount <= 0 || HP <= 0 || IsAttackInvincible)
                return 0;

            int previousHP = HP;
            Apply(-amount);
            return previousHP - HP;
        }

        /// <summary>
        /// Restores health without exceeding MaxHP.
        /// Returns the actual amount of HP restored.
        /// </summary>
        public int Heal(int amount)
        {
            if (amount <= 0 || HP <= 0 || HP >= MaxHP)
                return 0;

            int previousHP = HP;
            HP += amount;

            return HP - previousHP;
        }

        /// <summary>
        /// Called by attack states. Does not change the HP Set/Apply APIs.
        /// </summary>
        public void SetAttackInvincibility(bool on)
        {
            IsAttackInvincible = on && isActiveAndEnabled && HP > 0;
        }

        public void EnableAttackInvincibility() => SetAttackInvincibility(true);

        public void DisableAttackInvincibility() => SetAttackInvincibility(false);

        /// <summary>
        /// Sets health to a fixed value. When setMaxHP is true, value becomes
        /// the new maximum; otherwise it becomes current HP.
        /// </summary>
        public void Set(int value, bool clamped = true, bool setMaxHP = false)
        {
            if (setMaxHP)
            {
                MaxHP = Mathf.Max(1, value);

                if (clamped)
                    HP = Mathf.Clamp(HP, 0, MaxHP);
            }
            else
            {
                HP = clamped
                    ? Mathf.Clamp(value, 0, MaxHP)
                    : Mathf.Max(0, value);
            }
        }

        /// <summary>
        /// Positive values heal; negative values deal damage.
        /// If updateMaxHP is true, delta changes the maximum health.
        /// </summary>
        public void Apply(
            int delta,
            bool updateMaxHP = false,
            bool reflectMaxHPChangeToCurrent = false)
        {
            if (delta == 0)
                return;

            if (updateMaxHP)
            {
                int previousMaxHP = MaxHP;
                MaxHP = Mathf.Max(1, MaxHP + delta);

                if (!reflectMaxHPChangeToCurrent)
                    return;

                // Increasing maximum health can optionally grant the same
                // amount of current health. Decreasing it clamps current HP.
                if (MaxHP > previousMaxHP)
                    HP += MaxHP - previousMaxHP;
                else
                    HP = Mathf.Min(HP, MaxHP);

                return;
            }

            HP = Mathf.Clamp(HP + delta, 0, MaxHP);
        }

        /// <summary>
        /// Applies attack damage and configures stun, blink and knockback.
        /// Durations are expressed in seconds.
        /// </summary>
        public void ReceiveHit(
            int damage,
            Vector3 hitOrigin,
            float knockbackDistance,
            float knockbackDuration,
            AnimationCurve knockbackCurve,
            float stunDuration,
            float blinkDuration,
            float blinkInterval,
            Color blinkColor)
        {
            StartHitReaction(
                damage, hitOrigin, knockbackDistance, knockbackDuration,
                knockbackCurve, stunDuration, blinkDuration, blinkInterval,
                blinkColor, false);
        }

        /// <summary>
        /// Equivalent of ReceiveHit with durations expressed in musical beats.
        /// </summary>
        public void ReceiveHitBeats(
            int damage,
            Vector3 hitOrigin,
            float knockbackDistance,
            float knockbackBeats,
            AnimationCurve knockbackCurve,
            float stunBeats,
            float blinkBeats,
            float blinkIntervalBeats,
            Color blinkColor)
        {
            StartHitReaction(
                damage, hitOrigin, knockbackDistance, knockbackBeats,
                knockbackCurve, stunBeats, blinkBeats, blinkIntervalBeats,
                blinkColor, true);
        }

        private void StartHitReaction(
            int damage,
            Vector3 hitOrigin,
            float knockbackDistance,
            float knockbackDuration,
            AnimationCurve knockbackCurve,
            float stunDuration,
            float blinkDuration,
            float blinkInterval,
            Color blinkColor,
            bool useBeats)
        {
            // Attack i-frames cancel the entire hit, including damage and reactions.
            if (HP <= 0 || IsAttackInvincible || damage <= 0)
                return;

            Apply(-damage);

            // Lethal hits do not start a reaction coroutine.
            if (HP <= 0)
                return;

            Vector3 direction = transform.position - hitOrigin;
            direction.y = 0f;

            if (direction.sqrMagnitude < 0.0001f)
            {
                direction = transform.forward;
                direction.y = 0f;
            }

            if (direction.sqrMagnitude < 0.0001f)
                direction = Vector3.right;

            direction.Normalize();

            StopReaction();

            _reactionCoroutine = StartCoroutine(
                ReactToHit(
                    direction,
                    Mathf.Max(0f, knockbackDistance),
                    Mathf.Max(0f, knockbackDuration),
                    knockbackCurve,
                    Mathf.Max(0f, stunDuration),
                    Mathf.Max(0f, blinkDuration),
                    Mathf.Max(0.001f, blinkInterval),
                    blinkColor,
                    useBeats));
        }

        private IEnumerator ReactToHit(
            Vector3 direction,
            float distance,
            float knockbackDuration,
            AnimationCurve curve,
            float stunDuration,
            float blinkDuration,
            float blinkInterval,
            Color blinkColor,
            bool useBeats)
        {
            float elapsed = 0f;
            float previousProgress = 0f;
            float totalDuration = Mathf.Max(knockbackDuration, stunDuration, blinkDuration);

            // RhythmManager clock = useBeats ? RhythmManager.Instance : null;
            // bool useRhythmClock = useBeats && clock && clock.IsReady;
            // double beginBeat = useRhythmClock ? clock.CurrentBeat : 0d;

            SetStunned(stunDuration > 0f);

            while (elapsed < totalDuration)
            {
                // if (useRhythmClock)
                // {
                //     // Durations are in beats; elapsed remains in beat units.
                //     elapsed = Mathf.Max(elapsed, (float)(clock.CurrentBeat - beginBeat));
                // }
                // else
                // {
                //     // If the rhythm clock is unavailable, preserve beat-based
                //     // timing using the project's current default tempo (87 BPM).
                //     elapsed += Time.deltaTime * (useBeats ? 87f / 60f : 1f);
                // }

                float frameElapsed = Mathf.Min(elapsed, totalDuration);

                if (knockbackDuration > 0f && previousProgress < 1f)
                {
                    float t = Mathf.Clamp01(frameElapsed / knockbackDuration);
                    float progress = Mathf.Clamp01(curve != null ? curve.Evaluate(t) : t);
                    float movement = Mathf.Max(0f, progress - previousProgress) * distance;

                    if (_controller && _controller.enabled)
                    {
                        _controller.Move(direction * movement);
                    }
                    else
                    {
                        transform.position += direction * movement;
                    }

                    previousProgress = Mathf.Max(previousProgress, progress);
                }

                if (_spriteRenderer)
                {
                    bool blink = frameElapsed < blinkDuration &&
                                 Mathf.FloorToInt(frameElapsed / blinkInterval) % 2 == 0;
                    _spriteRenderer.color = blink ? blinkColor : _originalColor;
                }

                if (_isStunned && frameElapsed >= stunDuration)
                    SetStunned(false);

                yield return null;
            }

            ResetReaction();
            _reactionCoroutine = null;
        }

        private void SetStunned(bool stunned)
        {
            if (_isStunned == stunned)
                return;

            _isStunned = stunned;
            OnStunChanged?.Invoke(stunned);
        }

        private void ResetReaction()
        {
            if (_spriteRenderer)
                _spriteRenderer.color = _originalColor;

            SetStunned(false);
        }

        private void StopReaction()
        {
            if (_reactionCoroutine != null)
            {
                StopCoroutine(_reactionCoroutine);
                _reactionCoroutine = null;
            }

            ResetReaction();
        }

        private void RefreshHealthBar()
        {
            if (!_healthBar)
                return;

            _healthBar.maxValue = MaxHP;
            _healthBar.value = HP;
        }

        private void OnDisable()
        {
            IsAttackInvincible = false;
            StopReaction();
        }

        private void OnValidate()
        {
            _maxHP = Mathf.Max(1, _maxHP);
            RefreshHealthBar();
        }

        [ContextMenu("DIE MOTHERFUCKER")]
        public void ForceDie()
        {
            Set(0);
        }
    }
}
