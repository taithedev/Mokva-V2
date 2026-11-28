using System;
using UnityEngine;

namespace Mokra {
    public static class MokraNoise {
        public static event Action<Vector3,float> Heard;
        public static void Emit(Vector3 pos,float radius) {
            if(radius > 0) Heard?.Invoke(pos,radius);
        }
    }
}