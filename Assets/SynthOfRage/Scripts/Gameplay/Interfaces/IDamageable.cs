using SynthOfRage.Scripts.Gameplay.Unit;

namespace SynthOfRage.Scripts.Gameplay.Interfaces
{
    /// <summary>
    /// Contract that renders inheritors sensible to damages.
    /// <remarks>
    /// TODO: Should work with or without health module (training dummy)
    /// </remarks>
    /// </summary>
    public interface IDamageable

    {
    public void TakeDamage(int damage);
    }
}