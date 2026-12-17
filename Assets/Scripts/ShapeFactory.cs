using System.Collections.Generic;
using UnityEngine;

namespace SpeechBubble
{
    /// <summary>Builds the four meshes (all fit in a 1 m box) and the materials.
    /// Sphere/cube come from Unity primitives; pyramid and torus are generated.</summary>
    public static class ShapeFactory
    {
        static readonly Dictionary<ObjShape, Mesh> _cache = new Dictionary<ObjShape, Mesh>();
        static Mesh _ring;

        public static Mesh Get(ObjShape s)
        {
            Mesh m;
            if (_cache.TryGetValue(s, out m) && m != null) return m;
            switch (s)
            {
                case ObjShape.Sphere:  m = Primitive(PrimitiveType.Sphere); break;
                case ObjShape.Cube:    m = Primitive(PrimitiveType.Cube); break;
                case ObjShape.Pyramid: m = BuildPyramid(); break;
                default:               m = BuildTorus(0.35f, 0.15f, 32, 16); break;   // outer diameter 1
            }
            _cache[s] = m;
            return m;
        }

        /// <summary>Thin ring used as the target cue (outer diameter 1).</summary>
        public static Mesh Ring
        {
            get { if (_ring == null) _ring = BuildTorus(0.485f, 0.015f, 48, 8); return _ring; }
        }

        public static Material MakeMaterial(Color c)
        {
            var m = new Material(FindShader());
            m.color = c;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.15f);
            return m;
        }

        public static Shader FindShader()
        {
            foreach (var n in new[] { "Universal Render Pipeline/Lit", "Standard", "Sprites/Default" })
            {
                var s = Shader.Find(n);
                if (s != null) return s;
            }
            return null;
        }

        static Mesh Primitive(PrimitiveType t)
        {
            var go = GameObject.CreatePrimitive(t);
            var mesh = go.GetComponent<MeshFilter>().sharedMesh;
            UnityEngine.Object.Destroy(go);
            return mesh;
        }

        // Square-based pyramid, apex up, flat shaded.
        static Mesh BuildPyramid()
        {
            var A = new Vector3(-.5f, -.5f,  .5f);
            var B = new Vector3( .5f, -.5f,  .5f);
            var C = new Vector3( .5f, -.5f, -.5f);
            var D = new Vector3(-.5f, -.5f, -.5f);
            var T = new Vector3(0f, .5f, 0f);
            var faces = new[]
            {
                new[] { A, T, B }, new[] { B, T, C }, new[] { C, T, D }, new[] { D, T, A },   // sides
                new[] { A, C, D }, new[] { A, B, C },                                          // base
            };
            var verts = new List<Vector3>();
            var tris = new List<int>();
            foreach (var f in faces)
                foreach (var v in f) { tris.Add(verts.Count); verts.Add(v); }
            var m = new Mesh { name = "Pyramid" };
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        // Torus lying in the XY plane (axis = local Z), so it shows its hole to the user.
        static Mesh BuildTorus(float majorR, float minorR, int seg, int sides)
        {
            var verts = new Vector3[(seg + 1) * (sides + 1)];
            var norms = new Vector3[verts.Length];
            var tris = new int[seg * sides * 6];
            for (int i = 0; i <= seg; i++)
            {
                float u = i / (float)seg * Mathf.PI * 2f;
                var ring = new Vector3(Mathf.Cos(u), Mathf.Sin(u), 0f);
                for (int j = 0; j <= sides; j++)
                {
                    float v = j / (float)sides * Mathf.PI * 2f;
                    var n = ring * Mathf.Cos(v) + new Vector3(0f, 0f, Mathf.Sin(v));
                    int k = i * (sides + 1) + j;
                    verts[k] = ring * majorR + n * minorR;
                    norms[k] = n;
                }
            }
            int t = 0;
            for (int i = 0; i < seg; i++)
                for (int j = 0; j < sides; j++)
                {
                    int a = i * (sides + 1) + j, b = a + (sides + 1), c = a + 1, d = b + 1;
                    tris[t++] = a; tris[t++] = c; tris[t++] = b;
                    tris[t++] = c; tris[t++] = d; tris[t++] = b;
                }
            var m = new Mesh { name = "Torus" };
            m.vertices = verts; m.normals = norms; m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }
    }
}
