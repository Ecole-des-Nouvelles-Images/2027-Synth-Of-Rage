using UnityEngine;
using Avatar = _Old.Gameplay.Unit.Player.Avatar;

namespace _Dev.Christopher.Scripts.SystemTest.InputBlock
{
    public class CommandBlock : MonoBehaviour
    {
        [SerializeField] private Avatar _avatar;

        // private Stack<ICommand> _commands = new Stack<ICommand>();
        private Vector2 _moveVector;
        private Vector2 _moveInput;

        // private void AtkLCommandGenerator(InputAction.CallbackContext callbackContext)
        // {
        //     Debug.Log("AtkLCommandGenerator");
        //     _commands.Push(new AtkLCommand(_comboCounter));
        // }


        // public void ConsumeCommand(ICommand command)
        // {
        //     command.Execute();
        //     _commands.Clear();
        // }
        // public ICommand ReadCommand()
        // {
        //     if(_commands.Count > 0)
        //         return _commands.Peek();
        //     return null;
        // }
        public void IncreaseComboCounter()
        {
        }
        public void ResetComboCounter() {
        }
    }
}
