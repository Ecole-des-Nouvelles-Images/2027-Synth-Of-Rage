using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Serialization;

namespace SynthOfRage.Scripts.Utilities.Render
{
    [Serializable, VolumeComponentMenu("SynthOfRage/Toon Outline")]
    public sealed class OutlineVolume : VolumeComponent, IPostProcessComponent
    {
        [FormerlySerializedAs("overrideOutlineColor")] [Header("Outline")]
        public BoolParameter OverrideOutlineColor = new BoolParameter(false);
        [FormerlySerializedAs("outlineColor")] public ColorParameter OutlineColor =
            new ColorParameter(Color.black, true, false, true);

        [FormerlySerializedAs("overrideAccentColor")] [Header("Graffiti Accent")]
        public BoolParameter OverrideAccentColor = new BoolParameter(false);
        [FormerlySerializedAs("accentColor")] public ColorParameter AccentColor =
            new ColorParameter(new Color(1f, 0.02f, 0.38f, 1f), true, false, true);

        public bool IsActive()
        {
            return OverrideOutlineColor.value || OverrideAccentColor.value;
        }

        public bool IsTileCompatible() => false;
    }
}
