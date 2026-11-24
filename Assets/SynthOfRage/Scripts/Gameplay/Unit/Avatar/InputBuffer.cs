using System.Collections.Generic;
using UnityEngine;

namespace SynthOfRage.Scripts.Gameplay.Unit.Avatar
{
    public class InputBuffer
    {
        public const int StackSize = 1;
        private Stack<InputCommand> _commands;
        public Stack<InputCommand> Commands { get { return _commands; } }
        
        public InputBuffer()
        {
            _commands = new Stack<InputCommand>(StackSize);
        }
        public void StackInputCommand(InputCommand command)
        {
            if (_commands.Count > 0)
            {
                _commands.Pop();
            }
            else
            {
                UnityEngine.Debug.Log(" commands null");
            }
            if(CheckInputCommandPriority(command))
            {
                _commands.Push(command);
                UnityEngine.Debug.Log(Commands.Peek() + " >> ADDED" + " | Taille de la stack : " + _commands.Count);
            }
        }

        public void ClearBuffer()
        {
            _commands.Clear();
        }

        private bool CheckInputCommandPriority(InputCommand command)
        {
            if(_commands.Count > 0 && command.Priority > _commands.Peek().Priority || _commands.Count == 0)
                return true;
            return false;
        }
    }
}