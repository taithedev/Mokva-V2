using System.IO;
using UnityEditor;
using UnityEngine;
using static Mokra.MokraWorkshopAssets;

namespace Mokra {
    internal static class MokraIntakeTexture {
        internal static Texture2D Deck() {
            const string folder = Root + "/Textures/Intake";
            const string path = folder + "/Porcelain Deck.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing) return existing;
            Ensure(folder);
            const int size = 128;
            var pixels = new Color32[size * size];
            var texture = new Texture2D(size,size,TextureFormat.RGB24,false);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++) {
                    int seam = Mathf.Min(x % 32, 31 - x % 32, y % 32, 31 - y % 32);
                    int stipple = ((x * 3287) ^ (y * 3919)) & 7;
                    int h = seam == 0 ? 37 : seam == 1 ? 64 : seam == 2 ? 110 : 119;
                    int pore = x % 8 == 3 && y % 8 == 3 ? 21 : 0;
                    int patina = (int)(Mathf.PerlinNoise((x % 32) * .17f, (y % 32) * .17f) * 17);
                    byte red = (byte)(h + patina + stipple - pore);
                    pixels[y * size + x] = new Color32(red,(byte)(red + 4),(byte)(red + 6),255);
                }
            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(path,texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.anisoLevel = 2;
            importer.wrapMode = TextureWrapMode.Repeat;
            var android = importer.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.format = TextureImporterFormat.ASTC_6x6;
            android.maxTextureSize = size;
            importer.SetPlatformTextureSettings(android);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
