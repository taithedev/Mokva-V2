using UnityEngine;
namespace Mokra {
    public sealed class MokraTerminalKey : MonoBehaviour {
        public MokraTerminalKeyboard keyboard;public int index;
        #region Contact
        void OnTriggerEnter(Collider other){if(keyboard)keyboard.Enter(index,other);}
        void OnTriggerStay(Collider other){if(keyboard)keyboard.Enter(index,other);}
        void OnTriggerExit(Collider other){if(keyboard)keyboard.Exit(index,other);}
        #endregion
    }
}
