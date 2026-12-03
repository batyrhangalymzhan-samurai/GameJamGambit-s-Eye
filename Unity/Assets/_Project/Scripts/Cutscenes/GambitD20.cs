using UnityEngine;

namespace Horse.Gameplay.Gambit
{
    static class GambitD20
    {
        static Mesh mesh;
        internal static Mesh Mesh => mesh ? mesh : Create();

        static Mesh Create()
        {
            const float p = 1.618033989f;
            var points = new Vector3[]
            {
                new(-1,p,0), new(1,p,0), new(-1,-p,0), new(1,-p,0),
                new(0,-1,p), new(0,1,p), new(0,-1,-p), new(0,1,-p),
                new(p,0,-1), new(p,0,1), new(-p,0,-1), new(-p,0,1)
            };
            var faces = new[]
            {
                0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
            };
            var vertices = new Vector3[faces.Length];
            var triangles = new int[faces.Length];
            for (int i = 0; i < faces.Length; ++i)
            {
                vertices[i] = points[faces[i]].normalized;
                triangles[i] = i;
            }
            mesh = new Mesh { name = "Faceted D20", hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
