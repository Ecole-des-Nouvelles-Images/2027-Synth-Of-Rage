using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Serialization;

namespace _Dev.Vincent.Camera_Setup.Scripts.VCameraSystem

{
    public class VCameraSetup : MonoBehaviour
    {
        [FormerlySerializedAs("autoScrollCamera")]
        [Header("Cameras")]
        [SerializeField] private CinemachineCamera _autoScrollCamera;
        [FormerlySerializedAs("combatCamera")] [SerializeField] private CinemachineCamera _combatCamera;

        [FormerlySerializedAs("autoScrollDolly")]
        [Header("Auto Scroll")]
        [SerializeField] private CinemachineSplineDolly _autoScrollDolly;
        [FormerlySerializedAs("autoScrollGlobalSpeed")] [SerializeField] private float _autoScrollGlobalSpeed;

        [FormerlySerializedAs("combatDolly")]
        [Header("Combat Dolly")]
        [SerializeField] private CinemachineSplineDolly _combatDolly;

        [FormerlySerializedAs("combatEnabled")]
        [Header("Combat Steps")]
        [SerializeField] private bool _combatEnabled;
        [FormerlySerializedAs("combatKnots")] [SerializeField] private List<int> _combatKnots = new List<int> { 1, 5, 8 };
        [FormerlySerializedAs("combatTolerance")] [SerializeField] private float _combatTolerance = 0.01f;

        [FormerlySerializedAs("combatDecelerationDistance")]
        [Header("Combat Deceleration")]
        [SerializeField] private float _combatDecelerationDistance = 0.25f;

        private bool _combatMode;
        private int _currentCombatStep;

        private SplineAutoDolly.FixedSpeed _autoScrollFixedSpeed;
        private SplineAutoDolly.FixedSpeed _combatFixedSpeed;

        private void Start()
        {
            _autoScrollFixedSpeed =
                _autoScrollDolly.AutomaticDolly.Method as SplineAutoDolly.FixedSpeed;

            _combatFixedSpeed =
                _combatDolly.AutomaticDolly.Method as SplineAutoDolly.FixedSpeed;

            if (_autoScrollFixedSpeed == null)
            {
                Debug.LogError("Auto Scroll Dolly n'utilise pas Fixed Speed.");
                return;
            }

            if (_combatFixedSpeed == null)
            {
                Debug.LogError("Combat Dolly n'utilise pas Fixed Speed.");
                return;
            }

            _autoScrollFixedSpeed.Speed = _autoScrollGlobalSpeed;
            _combatFixedSpeed.Speed = _autoScrollGlobalSpeed;

            // Les deux Dolly commencent au même endroit.
            _combatDolly.CameraPosition = _autoScrollDolly.CameraPosition;

            // Les deux caméras restent actives.
            _autoScrollCamera.gameObject.SetActive(true);
            _combatCamera.gameObject.SetActive(true);

            // Seule AutoScroll est prioritaire au départ.
            ApplyCameraState();
        }

        private void Update()
        {
            // Le Combat Dolly suit toujours le Dolly principal
            // lorsqu'aucun combat n'est en cours.
            if (!_combatMode)
            {
                SynchronizeCombatDolly();
            }

            // Le joueur termine manuellement le combat.
            if (!_combatEnabled && _combatMode)
            {
                EndCombat();
            }

            // Recherche du prochain point de combat.
            if (!_combatMode && _currentCombatStep < _combatKnots.Count)
            {
                CheckCombatKnot();
            }
        }

        private void SynchronizeCombatDolly()
        {
            _combatDolly.CameraPosition = _autoScrollDolly.CameraPosition;
        }

        private void CheckCombatKnot()
        {
            int targetKnot = _combatKnots[_currentCombatStep];

            float currentPosition = _autoScrollDolly.CameraPosition;

            // Distance restante sur la spline avant le Knot.
            float distanceToKnot = targetKnot - currentPosition;

            // ---------------------------------------------------------
            // DECELERATION
            // ---------------------------------------------------------

            if (distanceToKnot <= _combatDecelerationDistance)
            {
                // 1 = vitesse normale
                // 0 = arrêt
                float speedMultiplier =
                    Mathf.Clamp01(
                        distanceToKnot / _combatDecelerationDistance
                    );

                // Décélération linéaire sur la spline.
                _autoScrollFixedSpeed.Speed =
                    _autoScrollGlobalSpeed * speedMultiplier;
            }
            else
            {
                // En dehors de la zone de décélération :
                // vitesse normale.
                _autoScrollFixedSpeed.Speed =
                    _autoScrollGlobalSpeed;
            }

            // ---------------------------------------------------------
            // DECLENCHEMENT DU COMBAT
            // ---------------------------------------------------------

            if (currentPosition >= targetKnot - _combatTolerance)
            {
                StartCombat(targetKnot);
            }
        }

        private void StartCombat(int targetKnot)
        {
            _combatMode = true;

            // Active automatiquement le bool.
            _combatEnabled = true;

            // Place les deux Dolly exactement sur le Knot.
            _autoScrollDolly.CameraPosition = targetKnot;
            _combatDolly.CameraPosition = targetKnot;

            // Garde Automatic Dolly actif,
            // mais arrête les deux Dolly.
            _autoScrollDolly.AutomaticDolly.Enabled = true;
            _combatDolly.AutomaticDolly.Enabled = true;

            _autoScrollFixedSpeed.Speed = 0f;
            _combatFixedSpeed.Speed = 0f;

            // Passe sur la caméra Combat.
            _autoScrollCamera.Priority.Value = 0;
            _combatCamera.Priority.Value = 10;

            _combatCamera.Prioritize();
        }

        private void EndCombat()
        {
            _combatMode = false;

            // Passe au prochain combat.
            _currentCombatStep++;

            // Synchronise les deux Dolly.
            _combatDolly.CameraPosition = _autoScrollDolly.CameraPosition;

            // Restaure la vitesse normale.
            _autoScrollFixedSpeed.Speed = _autoScrollGlobalSpeed;
            _combatFixedSpeed.Speed = _autoScrollGlobalSpeed;

            // S'assure que l'Automatic Dolly est bien actif.
            _autoScrollDolly.AutomaticDolly.Enabled = true;
            _combatDolly.AutomaticDolly.Enabled = true;

            // Retour à Auto Scroll.
            _autoScrollCamera.Priority.Value = 10;
            _combatCamera.Priority.Value = 0;

            _autoScrollCamera.Prioritize();
        }

        private void ApplyCameraState()
        {
            if (_combatMode)
            {
                _autoScrollCamera.Priority.Value = 0;
                _combatCamera.Priority.Value = 10;

                _combatCamera.Prioritize();
            }
            else
            {
                _autoScrollCamera.Priority.Value = 10;
                _combatCamera.Priority.Value = 0;

                _autoScrollCamera.Prioritize();
            }
        }
    }
}