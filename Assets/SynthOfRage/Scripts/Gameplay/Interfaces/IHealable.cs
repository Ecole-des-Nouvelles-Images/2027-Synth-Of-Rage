namespace SynthOfRage.Scripts.Gameplay.Interfaces
{
    /// <summary>
    /// Contract that allows inheritors to be affected by heal effects.
    /// </summary>
    public interface IHealable
    {
        public void Heal(int amount);
    }
}
