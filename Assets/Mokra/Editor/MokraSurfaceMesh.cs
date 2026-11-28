using System.Globalization;
using UnityEditor;
using UnityEngine;

namespace Mokra {
    public static class MokraSurfaceMesh {
        const string Folder = "Assets/Mokra/Generated/Geometry";
        public static void Apply(GameObject go, Vector3 size, float metersPerTile) {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Mokra/Generated", "Geometry");
            size = new Vector3(Mathf.Max(.01f,size.x),Mathf.Max(.01f,size.y),Mathf.Max(.01f,size.z));
            metersPerTile = Mathf.Max(.05f,metersPerTile);
            string Key(float v) => v.ToString("0.####",CultureInfo.InvariantCulture);
            string asset = Folder + "/Box_" + Key(size.x) + "_" + Key(size.y) + "_" + Key(size.z) + "_" + Key(metersPerTile) + ".asset";
            var filter = go.GetComponent<MeshFilter>();
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(asset);
            if (!mesh) {
                mesh = Object.Instantiate(filter.sharedMesh);
                mesh.name = System.IO.Path.GetFileNameWithoutExtension(asset);
                var vertices = mesh.vertices;
                var normals = mesh.normals;
                var uv = new Vector2[vertices.Length];
                for (int i=0;i<vertices.Length;i++) {
                    var v=Vector3.Scale(vertices[i],size);
                    var n=normals[i];
                    vertices[i]=v;
                    if (Mathf.Abs(n.y)>.5f) uv[i]=new Vector2(v.x,v.z * -Mathf.Sign(n.y))/metersPerTile;
                    else if (Mathf.Abs(n.x)>.5f) uv[i]=new Vector2(v.z * -Mathf.Sign(n.x),v.y)/metersPerTile;
                    else uv[i]=new Vector2(v.x * Mathf.Sign(n.z),v.y)/metersPerTile;
                }
                mesh.vertices=vertices;mesh.uv=uv;mesh.RecalculateBounds();mesh.RecalculateTangents();
                Unwrapping.GenerateSecondaryUVSet(mesh);
                AssetDatabase.CreateAsset(mesh,asset);
            }
            filter.sharedMesh=mesh;
            var box=go.GetComponent<BoxCollider>();
            if(box) {box.center=Vector3.zero;box.size=size;}
            go.transform.localScale=Vector3.one;
        }
    }
}