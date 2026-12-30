using System;
using System.Collections.Generic;
using Assets.Scripts.Effects.PrimitiveData;
using UnityEngine;
using UnityEngine.Rendering;
using Utility;

namespace Assets.Scripts.Effects
{
    [DefaultExecutionOrder(1000)]
    public class RoPrimitiveBatcher : MonoBehaviorSingleton<RoPrimitiveBatcher>
    {
        private class ShadowBatch
        {
            private const int MaxInstances = 400;
            private static readonly int ColorId = Shader.PropertyToID("_Color");
            private static readonly Color32[] WhiteQuad = { Color.white, Color.white, Color.white, Color.white };

            private readonly MaterialPropertyBlock properties = new();
            private readonly List<Matrix4x4> transforms = new();
            private readonly List<Vector4> colors = new();

            public int Draw(List<Entry> entries, int start)
            {
                var material = entries[start].Primitive.Material;
                var end = start + 1;
                while (end < entries.Count && entries[end].Primitive.Material == material)
                    end++;

                var i = start;
                if (start > 0)
                    while (i < end && entries[i].HasSameDepth(entries[start - 1]))
                        entries[i++].Draw();

                var batchEnd = end;
                if (end < entries.Count)
                    while (batchEnd > i && entries[batchEnd - 1].HasSameDepth(entries[end]))
                        batchEnd--;

                while (i < batchEnd)
                    i += DrawInstances(entries, i, batchEnd);
                while (i < end)
                    entries[i++].Draw();

                return end - start;
            }

            private int DrawInstances(List<Entry> entries, int start, int end)
            {
                var first = entries[start].Primitive;
                var size = first.GetPrimitiveData<Texture3DData>().Size;
                var mesh = first.UpdateMesh();
                mesh.SetColors(WhiteQuad);

                transforms.Clear();
                colors.Clear();
                end = Math.Min(start + MaxInstances, end);
                for (var i = start; i < end; i++)
                {
                    var entry = entries[i];
                    var data = entry.Primitive.GetPrimitiveData<Texture3DData>();
                    if (!size.Equals(data.Size))
                        break;

                    transforms.Add(entry.Transform);
                    colors.Add((Color)(Color32)data.Color);
                }

                properties.Clear();
                properties.SetVectorArray(ColorId, colors);
                var parameters = new RenderParams(first.Material) { matProps = properties };
                Graphics.RenderMeshInstanced(parameters, mesh, 0, transforms);
                return transforms.Count;
            }
        }

        private struct Entry
        {
            public RagnarokPrimitive Primitive;
            public Matrix4x4 Transform;
            public Vector3 Center;
            public int Queue;
            public float Depth;
            public int Order;

            public bool HasSameDepth(in Entry other) => Queue == other.Queue && Depth == other.Depth;

            public void Draw()
            {
                Graphics.RenderMesh(new RenderParams(Primitive.Material), Primitive.UpdateMesh(), 0, Transform);
            }

            public static int Compare(Entry a, Entry b)
            {
                var result = a.Queue.CompareTo(b.Queue);
                if (result != 0)
                    return result;

                result = b.Depth.CompareTo(a.Depth);
                return result != 0 ? result : a.Order.CompareTo(b.Order);
            }
        }

        private static readonly Comparison<Entry> CompareEntries = Entry.Compare;
        private readonly HashSet<RagnarokPrimitive> primitives = new();
        private readonly List<Entry> entries = new();
        private readonly List<Vector3> positions = new();
        private readonly List<Vector3> uvs = new();
        private readonly List<Color32> colors = new();
        private readonly List<int> indices = new();
        private readonly List<Mesh> combinedMeshes = new();
        private ShadowBatch shadows;

        internal static RoPrimitiveBatcher Register(RagnarokPrimitive primitive)
        {
            if (primitive.RenderHandler == null || primitive.Material == null || !RoEffectBatchingFeature.IsEnabled())
                return null;

            var group = primitive.Effect.SortingGroup;
            if (group != null && group.enabled)
                return null;

            var shader = primitive.Material.shader;
            var cache = ShaderCache.Instance;
            if (primitive.Material == EffectSharedMaterialManager.ShadowMaterial)
            {
                if (primitive.PrimitiveType != PrimitiveType.Texture3D || !SystemInfo.supportsInstancing || !primitive.Material.enableInstancing)
                    return null;
            }
            else if (shader != cache.AlphaBlendParticleShader && shader != cache.AlphaBlendNoZTestShader
                && shader != cache.AdditiveShader && shader != cache.AdditiveShaderNoZTest
                && shader != cache.PerspectiveAlphaShader && shader != cache.PerspectiveAdditiveShader
                && shader != cache.InvAlphaShader && shader != cache.AdditivePulseShader && shader != cache.EffectShader)
                return null;

            var batcher = Instance;
            batcher.primitives.Add(primitive);
            return batcher;
        }

        internal void Remove(RagnarokPrimitive primitive)
        {
            primitives.Remove(primitive);
        }

        private void OnDestroy()
        {
            foreach (var mesh in combinedMeshes)
                Destroy(mesh);
        }

        private void LateUpdate()
        {
            if (primitives.Count == 0)
                return;

            var camera = Camera.main;
            if (camera == null)
                return;

            var origin = camera.transform.position;
            var useAxis = camera.transparencySortMode == TransparencySortMode.CustomAxis;
            var axis = camera.transparencySortAxis;

            foreach (var primitive in primitives)
            {
                if (!primitive.IsActive || !primitive.Geometry.HasMesh() || !primitive.isActiveAndEnabled)
                    continue;

                var matrix = primitive.transform.localToWorldMatrix;
                var center = matrix.MultiplyPoint3x4(primitive.MeshCenter);
                var offset = center - origin;
                entries.Add(new Entry
                {
                    Primitive = primitive,
                    Transform = matrix,
                    Center = center,
                    Queue = primitive.Material.renderQueue,
                    Depth = useAxis ? Vector3.Dot(offset, axis) : offset.sqrMagnitude,
                    Order = entries.Count
                });
            }

            if (entries.Count == 0)
                return;

            entries.Sort(CompareEntries);
            DrawBatches();
            entries.Clear();
        }

        private bool CanCombine(int index)
        {
            var entry = entries[index];
            return !entry.Primitive.SkipClearingMeshBuilder
                && (index == 0 || !entry.HasSameDepth(entries[index - 1]))
                && (index + 1 == entries.Count || !entry.HasSameDepth(entries[index + 1]));
        }

        private void DrawBatches()
        {
            var shadowMaterial = EffectSharedMaterialManager.ShadowMaterial;
            var meshIndex = 0;
            for (var i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                var material = entry.Primitive.Material;
                if (material == shadowMaterial)
                {
                    shadows ??= new ShadowBatch();
                    i += shadows.Draw(entries, i) - 1;
                    continue;
                }

                var first = i;
                if (CanCombine(i))
                {
                    while (i + 1 < entries.Count && entries[i + 1].Primitive.Material == material && CanCombine(i + 1))
                        i++;
                }

                if (first == i)
                    entry.Draw();
                else
                    DrawCombined(first, i, meshIndex++);
            }
        }

        private void DrawCombined(int first, int last, int meshIndex)
        {
            positions.Clear();
            uvs.Clear();
            colors.Clear();
            indices.Clear();
            for (var i = first; i <= last; i++)
            {
                var entry = entries[i];
                entry.Primitive.Geometry.AppendTo(positions, uvs, colors, indices, entry.Transform);
            }

            if (meshIndex == combinedMeshes.Count)
            {
                var batchMesh = new Mesh { name = "Ragnarok Primitives" };
                batchMesh.MarkDynamic();
                combinedMeshes.Add(batchMesh);
            }

            var mesh = combinedMeshes[meshIndex];
            if (mesh.vertexCount != positions.Count)
                mesh.Clear();
            if (positions.Count > ushort.MaxValue)
                mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(positions);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);

            var bounds = mesh.bounds;
            var center = entries[last].Center;
            var delta = bounds.center - center;
            bounds.center = center;
            bounds.extents += Vector3.Max(delta, -delta);
            var parameters = new RenderParams(entries[first].Primitive.Material) { worldBounds = bounds };
            Graphics.RenderMesh(parameters, mesh, 0, Matrix4x4.identity);
        }
    }
}
