using System.Collections.Generic;
using _Old.Gameplay.Unit.Player.Movement.Utils;
using SynthOfRage.Scripts.Gameplay.SO.Camera;
using UnityEngine;
using UnityEngine.Serialization;

namespace _Dev.Vincent.Camera_Setup.Scripts.VCameraSystem
{
    public class CombatKnot : MonoBehaviour
    {
        [FormerlySerializedAs("knotIndex")]
        [Header("Spline")]
        [Tooltip("Index du Knot sur la spline qui déclenche le combat.")]
        [SerializeField] private int _knotIndex;

        [FormerlySerializedAs("combatCenter")]
        [Header("Combat")]
        [Tooltip("Centre de référence du combat.")]
        [SerializeField] private Transform _combatCenter;

        [FormerlySerializedAs("movementSpace")]
        [Tooltip("Movement Space utilisé pendant ce combat.")]
        [SerializeField] private Transform _movementSpace;

        [FormerlySerializedAs("nextMovementSpace")]
        [Header("Next Movement Space")]
        [Tooltip("Movement Space utilisé après la fin de ce combat.")]
        [SerializeField] private MovementSpace _nextMovementSpace;

        [FormerlySerializedAs("cameraPresetSo")]
        [Header("Camera")]
        [Tooltip("Preset caméra appliqué lors de l'entrée en combat.")]
        [SerializeField] private VCameraPresetSO _cameraPresetSo;

        [FormerlySerializedAs("startShakePresetSo")]
        [Header("Camera Shake")]
        [Tooltip("Shake joué au début du combat.")]
        [SerializeField] private VCameraShakePresetSO _startShakePresetSo;

        [FormerlySerializedAs("startShakeDelay")]
        [Tooltip("Délai avant le shake de début de combat.")]
        [SerializeField, Min(0f)] private float _startShakeDelay;

        [FormerlySerializedAs("endShakePresetSo")]
        [Tooltip("Shake joué à la fin du combat.")]
        [SerializeField] private VCameraShakePresetSO _endShakePresetSo;

        [FormerlySerializedAs("endShakeDelay")]
        [Tooltip("Délai avant le shake de fin de combat.")]
        [SerializeField, Min(0f)] private float _endShakeDelay;

        [FormerlySerializedAs("objectsToEnable")]
        [Header("Combat Objects")]
        [Tooltip("Objets activés au début du combat.")]
        [SerializeField] private List<GameObject> _objectsToEnable = new();

        [FormerlySerializedAs("objectsToDisable")]
        [Tooltip("Objets désactivés à la fin du combat.")]
        [SerializeField] private List<GameObject> _objectsToDisable = new();

        [FormerlySerializedAs("showGizmos")]
        [Header("Debug Gizmos")]
        [SerializeField] private bool _showGizmos = true;
        [FormerlySerializedAs("showCameraFrustum")] [SerializeField] private bool _showCameraFrustum = true;
        [FormerlySerializedAs("centerGizmoSize")] [SerializeField, Min(0f)] private float _centerGizmoSize = 0.5f;
        [FormerlySerializedAs("cameraGizmoSize")] [SerializeField, Min(0f)] private float _cameraGizmoSize = 0.35f;
        [FormerlySerializedAs("axisLength")] [SerializeField, Min(0f)] private float _axisLength = 1.5f;

        public int KnotIndex => _knotIndex;
        public Transform CombatCenter => _combatCenter;
        public Transform MovementSpace => _movementSpace;
        public MovementSpace NextMovementSpace => _nextMovementSpace;
        public VCameraPresetSO CameraPresetSo => _cameraPresetSo;

        public VCameraShakePresetSO StartShakePresetSo => _startShakePresetSo;
        public float StartShakeDelay => _startShakeDelay;
        public VCameraShakePresetSO EndShakePresetSo => _endShakePresetSo;
        public float EndShakeDelay => _endShakeDelay;

        public void EnableCombatObjects() => SetObjectsActive(_objectsToEnable, true);
        public void DisableCombatObjects() => SetObjectsActive(_objectsToDisable, false);

        private static void SetObjectsActive(List<GameObject> objects, bool active)
        {
            if (objects == null) return;

            for (int i = 0; i < objects.Count; i++)
                if (objects[i] != null)
                    objects[i].SetActive(active);
        }

        private void OnDrawGizmos()
        {
            if (!_showGizmos) return;

            DrawCombatCenter();
            DrawMovementSpace();
            DrawNextMovementSpace();
            DrawPresetCamera();
            DrawKnotLabel();
        }

        private void DrawCombatCenter()
        {
            if (_combatCenter == null) return;

            Gizmos.matrix = _combatCenter.localToWorldMatrix;
            Gizmos.DrawWireSphere(Vector3.zero, _centerGizmoSize);
            DrawAxes(Vector3.zero, Quaternion.identity, _axisLength);
            Gizmos.matrix = Matrix4x4.identity;
        }

        private void DrawMovementSpace()
        {
            if (_movementSpace == null) return;

            Gizmos.matrix = _movementSpace.localToWorldMatrix;
            DrawAxes(Vector3.zero, Quaternion.identity, _axisLength);
            Gizmos.matrix = Matrix4x4.identity;

            Vector3 center = _movementSpace.position;
            Vector3 right = _movementSpace.right * 2f;
            Vector3 forward = _movementSpace.forward * 2f;

            Vector3 p1 = center - right;
            Vector3 p2 = center + right;
            Vector3 p3 = center + right + forward;
            Vector3 p4 = center - right + forward;

            Gizmos.DrawLine(p1, p2);
            Gizmos.DrawLine(p2, p3);
            Gizmos.DrawLine(p3, p4);
            Gizmos.DrawLine(p4, p1);
        }

        private void DrawNextMovementSpace()
        {
            if (_nextMovementSpace == null) return;

            Vector3 start = _combatCenter != null ? _combatCenter.position : transform.position;
            Vector3 end = _nextMovementSpace.transform.position;

            Gizmos.DrawLine(start, end);
            Gizmos.DrawWireSphere(end, 0.2f);
        }

        private void DrawPresetCamera()
        {
            if (_combatCenter == null || _cameraPresetSo == null) return;

            Vector3 cameraPosition = _combatCenter.TransformPoint(_cameraPresetSo.CameraOffset);
            Quaternion cameraRotation = _combatCenter.rotation * Quaternion.Euler(_cameraPresetSo.CameraRotation);

            Gizmos.DrawLine(_combatCenter.position, cameraPosition);

            Gizmos.matrix = Matrix4x4.TRS(cameraPosition, cameraRotation, Vector3.one);
            Gizmos.DrawWireSphere(Vector3.zero, _cameraGizmoSize);
            Gizmos.DrawLine(Vector3.zero, Vector3.forward * _axisLength);

            if (_showCameraFrustum)
                Gizmos.DrawFrustum(Vector3.zero, _cameraPresetSo.FieldOfView, 5f, 0.1f, 16f / 9f);

            Gizmos.matrix = Matrix4x4.identity;
        }

        private static void DrawAxes(Vector3 position, Quaternion rotation, float length)
        {
            Gizmos.DrawLine(position, position + rotation * Vector3.right * length);
            Gizmos.DrawLine(position, position + rotation * Vector3.up * length);
            Gizmos.DrawLine(position, position + rotation * Vector3.forward * length);
        }

        private void DrawKnotLabel()
        {
#if UNITY_EDITOR
            Vector3 position = _combatCenter != null ? _combatCenter.position + Vector3.up * 1.5f : transform.position;
            string nextSpace = _nextMovementSpace != null ? _nextMovementSpace.name : "NONE";

            UnityEditor.Handles.Label(position, $"Combat Knot : {_knotIndex}\nNext Space : {nextSpace}");
#endif
        }
    }
}