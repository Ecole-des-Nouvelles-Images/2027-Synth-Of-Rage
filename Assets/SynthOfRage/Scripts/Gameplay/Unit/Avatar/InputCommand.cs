namespace SynthOfRage.Scripts.Gameplay.Unit.Avatar
{
    public abstract class InputCommand
    {
        private int _priority = 2;
        public int Priority { get; protected set; }
        
    }
}