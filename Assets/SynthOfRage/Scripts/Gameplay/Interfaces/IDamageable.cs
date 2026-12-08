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
        /// <summary>Hurt the <see cref="SynthOfRage.Scripts.Gameplay.Unit.UnitBase">Unit</see> and reduce its HPs by a relative amount</summary>
        /// <param name="amount">The relative amount of Health Points to reduce.</param>
        public void Hit(int amount);
    }
}
