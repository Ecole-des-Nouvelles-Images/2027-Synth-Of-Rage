namespace SynthOfRage.Scripts.Utilities
{
    public static class CustomEnumLib
    {
        // The old Priority enum was removed: the live priority scale is the int one defined by
        // InputCommandFactory (CommandPriority consts), matched against StateSO._cancelPriority bars.

        public enum CombatState
        {
            None,
            LightAttack,
            HeavyAttack
        }

        public enum AnimationState
        {
            None,
            Start,
            Active,
            Recover,
            End
        }
    }
}