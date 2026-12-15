
using UnityEngine;
using UnityEngine.Serialization;

namespace SynthOfRage.Scripts.Utilities.Render
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Renderer))]
    public class Sprite3DOutlineToggle : MonoBehaviour
    {
        private static readonly int _outlineEnabledID =
            Shader.PropertyToID("_SpriteOutlineEnabled");

        private static readonly int _outlineOcclusionEnabledID =
            Shader.PropertyToID("_SpriteOutlineOcclusionEnabled");

        [FormerlySerializedAs("useOutline")]
        [Header("Outline")]
        [SerializeField]
        private bool _useOutline = true;

        [FormerlySerializedAs("affectOtherOutlines")] [SerializeField]
        private bool _affectOtherOutlines = true;

        [FormerlySerializedAs("targetRenderer")]
        [Header("Renderer")]
        [SerializeField]
        private Renderer _targetRenderer;

        private MaterialPropertyBlock _propertyBlock;

        public bool UseOutline => _useOutline;
        public bool AffectOtherOutlines => _affectOtherOutlines;

        private void Awake()
        {
            Initialize();
            RefreshOutline();
        }

        private void OnEnable()
        {
            Initialize();
            RefreshOutline();
        }

        private void OnValidate()
        {
            if (_targetRenderer == null)
                _targetRenderer = GetComponent<Renderer>();

            if (!Application.isPlaying)
            {
                Initialize();
                RefreshOutline();
            }
        }

        private void Reset()
        {
            _targetRenderer = GetComponent<Renderer>();
        }

        private void Initialize()
        {
            if (_targetRenderer == null)
                _targetRenderer = GetComponent<Renderer>();

            if (_propertyBlock == null)
                _propertyBlock = new MaterialPropertyBlock();
        }

        public void SetOutlineEnabled(bool isEnabled)
        {
            _useOutline = isEnabled;
            RefreshOutline();
        }

        public void EnableOutline() => SetOutlineEnabled(true);
        public void DisableOutline() => SetOutlineEnabled(false);
        public void ToggleOutline() => SetOutlineEnabled(!_useOutline);

        public void SetAffectOtherOutlines(bool isEnabled)
        {
            _affectOtherOutlines = isEnabled;
            RefreshOutline();
        }

        public void EnableOtherOutlinesOcclusion() =>
            SetAffectOtherOutlines(true);

        public void DisableOtherOutlinesOcclusion() =>
            SetAffectOtherOutlines(false);

        public void ToggleOtherOutlinesOcclusion() =>
            SetAffectOtherOutlines(!_affectOtherOutlines);

        public void RefreshOutline()
        {
            if (_targetRenderer == null)
                return;

            Initialize();

            // Preserve existing properties set by other systems.
            _targetRenderer.GetPropertyBlock(_propertyBlock);

            _propertyBlock.SetFloat(
                _outlineEnabledID,
                _useOutline ? 1f : 0f
            );

            _propertyBlock.SetFloat(
                _outlineOcclusionEnabledID,
                _affectOtherOutlines ? 1f : 0f
            );

            _targetRenderer.SetPropertyBlock(_propertyBlock);
        }
    }
}
