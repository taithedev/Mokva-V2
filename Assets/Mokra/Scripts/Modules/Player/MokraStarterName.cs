using System;
using System.Security.Cryptography;
using System.Text;
namespace Mokra {
    public static class MokraStarterName {
        static string cachedIdentity,cachedName;static int cachedAttempt;
        public static string For(string identity,int attempt=0){
            if(string.IsNullOrEmpty(identity))identity="local-"+UnityEngine.SystemInfo.deviceUniqueIdentifier;
            if(identity==cachedIdentity&&attempt==cachedAttempt)return cachedName;
            using(var hash=SHA256.Create()){
                var bytes=hash.ComputeHash(Encoding.UTF8.GetBytes(identity+":"+attempt));
                uint n=((uint)bytes[0]<<24)|((uint)bytes[1]<<16)|((uint)bytes[2]<<8)|bytes[3];
                cachedIdentity=identity;cachedAttempt=attempt;return cachedName="ape-"+(n%100000000).ToString("D8");
            }
        }
    }
}
