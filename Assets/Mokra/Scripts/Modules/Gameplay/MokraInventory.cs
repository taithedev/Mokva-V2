using System.Collections.Generic;
using UnityEngine;

namespace Mokra {
    public class MokraInventory : MonoBehaviour {
        public HashSet<string> cards=new HashSet<string>();
        public void Clear(){cards.Clear();}
    }
}