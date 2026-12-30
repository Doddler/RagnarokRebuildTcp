using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Assets.Scripts.Utility
{
    public class MeshBuilder
    {
        private List<Vector3> vertices = new();
        private List<Vector3> normals = new();
        private List<Vector2> uvs = new();
        private List<Vector3> uv3s = new();
        private List<int> triangles = new();
        private List<Color> colors = new();
        private List<Color32> color32s = new();

        private int startIndex = 0;
        private bool useUv3 = false;

        public bool HasData => vertices.Count > 0;
        public bool RequiresMultipleMeshes => vertices.Count > 65000;
        public void StartTriangle() => startIndex = vertices.Count;
        public int TriangleCount => triangles.Count;

        //public int VertexCount => vertices.Count;

        public void AddColor(Color c) => colors.Add(c);
        public void AddVertex(Vector3 v) => vertices.Add(v);
        public void AddNormal(Vector3 n) => normals.Add(n);
        public void AddUV(Vector2 v) => uvs.Add(v);
        public void AddTriangle(int i) => triangles.Add(i);
        public void AddTriangle(int v0, int v1, int v2)
        {
            triangles.Add(v0);
            triangles.Add(v1);
            triangles.Add(v2);
        }

        public void ClearVertex() => vertices.Clear();

        public bool HasMesh() => triangles.Count > 0;

        internal Vector3 GetCenter()
        {
            var min = vertices[0];
            var max = min;
            for (var i = 1; i < vertices.Count; i++)
            {
                min = Vector3.Min(min, vertices[i]);
                max = Vector3.Max(max, vertices[i]);
            }

            return (min + max) * 0.5f;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float MultiplyAdd(float a, float b, float c) => (float)((double)a * b + c);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static Vector3 TransformVertex(in Matrix4x4 m, Vector3 v)
        {
            return new Vector3(
                MultiplyAdd(m.m02, v.z, MultiplyAdd(m.m00, v.x, m.m01 * v.y)) + m.m03,
                MultiplyAdd(m.m12, v.z, MultiplyAdd(m.m10, v.x, m.m11 * v.y)) + m.m13,
                MultiplyAdd(m.m22, v.z, MultiplyAdd(m.m20, v.x, m.m21 * v.y)) + m.m23);
        }

        internal void AppendTo(List<Vector3> positions, List<Vector3> texCoords, List<Color32> tints, List<int> indices, in Matrix4x4 transform)
        {
            var offset = positions.Count;
            for (var i = 0; i < vertices.Count; i++)
                positions.Add(TransformVertex(transform, vertices[i]));

            if (useUv3)
                texCoords.AddRange(uv3s);
            else
                for (var i = 0; i < uvs.Count; i++)
                    texCoords.Add(uvs[i]);

            if (colors.Count > 0)
                for (var i = 0; i < colors.Count; i++)
                    tints.Add(colors[i]);
            else
                tints.AddRange(color32s);

            for (var i = 0; i < triangles.Count; i++)
                indices.Add(offset + triangles[i]);
        }

        public void Clear()
        {
            vertices.Clear();
            normals.Clear();
            uvs.Clear();
            triangles.Clear();
            colors.Clear();
            color32s.Clear();
            uv3s.Clear();
            useUv3 = false;
        }

        public void SetAllVertexColors(Color32 color)
        {
            colors.Clear();
            color32s.Clear();
            for (var i = 0; i < vertices.Count; i++)
                color32s.Add(color);
        }
        
        
        public void FillEmptyNormals()
        {
            for(var i = 0; i < vertices.Count; i++)
                normals.Add(Vector3.up);
        }


        public void AddFullTriangle(Vector3[] vertArray, Vector3[] normalArray, Vector2[] uvArray, Color32[] colorArray, int[] triangleArray)
        {
            StartTriangle();
            AddVertices(vertArray);
            AddNormals(normalArray);
            AddUVs(uvArray);
            if (colors != null)
                AddColor32s(colorArray);

            AddTriangles(triangleArray);
        }

        public void AddQuad(Vector3[] vertArray, Vector3[] normalArray, Vector2[] uvArray, Color32[] colorArray)
        {
            var tri = vertices.Count;

#if DEBUG
            if (vertArray.Length != 4 || normalArray.Length != 4 || uvArray.Length != 4)
                throw new Exception("AddQuad was passed incorrect parameters! Oh no!");
#endif

            AddVertices(vertArray);
            AddNormals(normalArray);
            AddUVs(uvArray);
            AddColor32s(colorArray);
            triangles.Add(tri);
            triangles.Add(tri + 1);
            triangles.Add(tri + 2);
            triangles.Add(tri + 1);
            triangles.Add(tri + 3);
            triangles.Add(tri + 2);
        }
        
        
        public void AddQuad(Vector3[] vertArray, Vector3[] normalArray, Vector2[] uvArray, Color[] colorArray)
        {
            var tri = vertices.Count;

#if DEBUG
            if (vertArray.Length != 4 || normalArray.Length != 4 || uvArray.Length != 4)
                throw new Exception("AddQuad was passed incorrect parameters! Oh no!");
#endif

            AddVertices(vertArray);
            AddNormals(normalArray);
            AddUVs(uvArray);
            AddColors(colorArray);
            triangles.Add(tri);
            triangles.Add(tri + 1);
            triangles.Add(tri + 2);
            triangles.Add(tri + 1);
            triangles.Add(tri + 3);
            triangles.Add(tri + 2);
        }

        public void AddPerspectiveQuad(Vector3[] vertArray, Vector3[] normalArray, Vector3[] uvArray, Color32[] colorArray)
        {
            var tri = vertices.Count;

#if DEBUG
            if (vertArray.Length != 4 || normalArray.Length != 4 || uvArray.Length != 4)
                throw new Exception("AddPerspectiveQuad was passed incorrect parameters! Oh no!");
#endif

            AddVertices(vertArray);
            AddNormals(normalArray);
            AddUV3s(uvArray);
            AddColor32s(colorArray);
            triangles.Add(tri);
            triangles.Add(tri + 1);
            triangles.Add(tri + 2);
            triangles.Add(tri + 1);
            triangles.Add(tri + 3);
            triangles.Add(tri + 2);
        }

        public void AddVertices(Vector3[] vertArray)
        {
            foreach (var v in vertArray)
                vertices.Add(v);
        }

        public void AddNormals(Vector3[] normalArray)
        {
            foreach (var n in normalArray)
                normals.Add(n);
        }

        public void AddUVs(Vector2[] uvArray)
        {
#if UNITY_EDITOR
            if (uv3s.Count > 0)
                throw new Exception("Cannot use UV2 and UV3 in the same mesh!");
#endif
            foreach (var uv in uvArray)
                uvs.Add(uv);
        }

        public void AddUV3s(Vector3[] uvArray)
        {
#if UNITY_EDITOR
            if (uvs.Count > 0)
                throw new Exception("Cannot use UV2 and UV3 in the same mesh!");
#endif
            foreach (var uv in uvArray)
                uv3s.Add(uv);

            useUv3 = true;
        }


        public void AddTriangles(int[] triArray)
        {
            foreach (var t in triArray)
                triangles.Add(startIndex + t);
        }

        public void AddColors(Color[] colorArray)
        {
            if (colorArray == null)
                return;
            foreach (var c in colorArray)
                color32s.Add(c);
        }


        public void AddColor32s(Color32[] colorArray)
        {
            if (colorArray == null)
                return;
            foreach (var c in colorArray)
                color32s.Add(c);
        }

        public Mesh Build(string name = "Mesh", bool buildSecondaryUVs = false, int compressionLevel = 0)
        {
            if (!HasMesh())
                return new Mesh();

            var mesh = new Mesh();
            mesh.name = name;

#if UNITY_EDITOR
            if (vertices.Count != color32s.Count && colors.Count == 0)
                Debug.Log($"Mesh Builder for mesh '{name}' was not given an equal number of colors ({color32s.Count}) as verticies ({vertices.Count}).");
#endif

            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            if (!useUv3)
                mesh.SetUVs(0, uvs);
            else
                mesh.SetUVs(0, uv3s);
            if (colors.Count > 0)
                mesh.SetColors(colors);
            if (color32s.Count > 0)
                mesh.SetColors(color32s);

            //mesh.vertices = vertices.ToArray();
            //mesh.normals = normals.ToArray();
            //mesh.uv = uvs.ToArray();
            //mesh.triangles = triangles.ToArray();
            //mesh.colors = colors.ToArray();

            mesh.RecalculateBounds();
            //mesh.RecalculateTangents();
            mesh.Optimize();
            mesh.OptimizeIndexBuffers();
            mesh.OptimizeReorderVertexBuffer();
#if UNITY_EDITOR
            if (compressionLevel == 0)
                MeshUtility.SetMeshCompression(mesh, ModelImporterMeshCompression.Off);
            if (compressionLevel == 1)
                MeshUtility.SetMeshCompression(mesh, ModelImporterMeshCompression.Low);
            if (compressionLevel == 2)
                MeshUtility.SetMeshCompression(mesh, ModelImporterMeshCompression.Medium);
            if (compressionLevel == 3)
                MeshUtility.SetMeshCompression(mesh, ModelImporterMeshCompression.High);

            if (buildSecondaryUVs)
                Unwrapping.GenerateSecondaryUVSet(mesh, MeshBuilder.GetUnwrapParam());
#endif
            return mesh;
        }

        public Mesh[] BuildMulti(string name = "Mesh", bool buildSecondaryUVs = false)
        {
            if (!HasMesh())
                return new Mesh[] { };

            var meshCount = Mathf.CeilToInt(vertices.Count / 40000f);
            var meshes = new Mesh[meshCount];
            for (var i = 0; i < meshCount; i++)
            {
                var mesh = new Mesh();
                mesh.name = name;

                var start = i * 40000;
                var count = Mathf.Clamp(vertices.Count - start, 0, 40000);
                var triCount = count / 4 * 6;
                // Debug.Log($"{start} {count} {triCount}");

                // if (vertices.Count != color32s.Count && colors.Count == 0)
                //     Console.WriteLine("AAAAA");

                mesh.SetVertices(vertices.GetRange(start, count));
                mesh.SetTriangles(triangles.GetRange(0, triCount), 0);
                if(normals.Count > 0)
                    mesh.SetNormals(normals.GetRange(start, count));
                if (!useUv3)
                    mesh.SetUVs(0, uvs.GetRange(start, count));
                else
                    mesh.SetUVs(0, uv3s.GetRange(start, count));
                if (colors.Count > 0)
                    mesh.SetColors(colors.GetRange(start, count));
                if (color32s.Count > 0)
                    mesh.SetColors(color32s.GetRange(start, count));

                mesh.RecalculateBounds();
                mesh.Optimize();
                mesh.OptimizeIndexBuffers();
                mesh.OptimizeReorderVertexBuffer();
                meshes[i] = mesh;
            }

            return meshes;
        }

        public Mesh ApplyToMesh(Mesh mesh, bool buildSecondaryUVs = false)
        {
            if(mesh.vertexCount != vertices.Count)
                mesh.Clear();

            
            // Debug.Log(vertices.Count);
                
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            if (!useUv3)
                mesh.SetUVs(0, uvs);
            else
                mesh.SetUVs(0, uv3s);

            ApplyColors(mesh);
            mesh.RecalculateBounds();

            //mesh.RecalculateTangents();
            //mesh.Optimize();
            //mesh.OptimizeIndexBuffers();
            //mesh.OptimizeReorderVertexBuffer();

#if UNITY_EDITOR
            if (buildSecondaryUVs)
                Unwrapping.GenerateSecondaryUVSet(mesh);
#endif

            return mesh;
        }

        public void ApplyColors(Mesh mesh)
        {
            if (colors.Count > 0)
            {
                color32s.Clear();
                for(var i = 0; i < colors.Count; i++)
                    color32s.Add(colors[i]);
                mesh.SetColors(colors);
            }

            if (color32s.Count > 0)
            {
                // colors.Clear();
                // for(var i = 0; i < color32s.Count; i++)
                //     colors.Add(color32s[i]);
                mesh.SetColors(color32s);
            }
        }

#if UNITY_EDITOR
        public static UnwrapParam GetUnwrapParam(float hardAngle = 88f, float packMargin = 20f, float angleError = 8f, float areaError = 15f)
        {
            return new UnwrapParam()
            {
                angleError = Mathf.Clamp(angleError, 1f, 75f) * .01f,
                areaError = Mathf.Clamp(areaError, 1f, 75f) * .01f,
                hardAngle = Mathf.Clamp(hardAngle, 0f, 180f),
                packMargin = Mathf.Clamp(packMargin, 1f, 64) * .001f
            };
        }
#endif

        public MeshBuilder()
        {
        }
    }
}
