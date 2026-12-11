using SynthOfRage.Scripts.Gameplay.SO.States;

namespace SynthOfRage.Scripts.Gameplay.Common.Data
{
    /// <summary>
    /// Data tag on <see cref="AttackStateSO"/> telling the owning unit's factory (<c>UnitBase.CreateState</c>)
    /// which concrete behavior class to instantiate for the asset — e.g. the Avatar pairs
    /// <see cref="LightAttackA2"/> with <c>AvatarStateLightAttack2</c>. Lets one SO type (e.g. all combo hits are
    /// plain <c>AttackMeleeStateSO</c>) drive several concrete states without mirroring SO subclasses per state.
    /// <see cref="Generic"/> (the default) means "no concrete behavior mapped": the unit's factory returns
    /// <c>null</c> and <c>FSM.Init</c> logs an error, so every attack asset must declare a concrete behavior.
    /// Chaining/routing mechanics are data-driven on <c>BaseState</c> and never constrain the class choice.
    /// </summary>
    public enum EAttackBehavior
    {
        Generic = 0,

        LightAttackA,
        LightAttackA2,
        LightAttackA3,
        LightAttackA4,

        HeavyAttackBase,
        HeavyAttackA2,

        AirLightAttack,
        AirHeavyAttack,
    }
}
