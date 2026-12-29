using System;
using System.Collections.Generic;
using Assets.Scripts.Objects;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static Assets.Scripts.Objects.RoEffectAnimationBatcher;

namespace Assets.Scripts.Editor
{
    public class RoEffectAnimationImporter : AssetPostprocessor
    {
        private const string ShaderPath = "Assets/Shaders/EffectAnimationInstanced.shader";
        private const int PixelsPerQuad = 5;
        private const int MaxTextureSize = 4096;

        private enum LayerBlend
        {
            Additive,
            UnscaledAdditive,
            Alpha
        }

        public override uint GetVersion() => 1;

        private void OnPostprocessPrefab(GameObject root)
        {
            if (!assetPath.StartsWith("Assets/Effects/Prefabs/", StringComparison.Ordinal))
                return;

            if (!root.TryGetComponent<RoEffectRenderer>(out var effect) || !SupportsPlayback(effect))
                return;

            var animation = effect.Anim;
            if (animation == null)
                return;

            context.DependsOnSourceAsset(AssetDatabase.GetAssetPath(animation));
            if (animation.Atlas == null || animation.MaxKey < 1)
                return;

            context.DependsOnArtifact(ShaderPath);
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (shader != null)
                effect.AnimationBatcher = CreateBatch(effect, shader);
        }

        private static int GetMaterialIndex(List<LayerBlend> blends, in StrLayerFrame sample)
        {
            var srcBlend = sample.SourceBlend;
            var destBlend = sample.DestinationBlend;

            LayerBlend blend;
            if (srcBlend == 5 && destBlend == 7)
                blend = LayerBlend.Additive;
            else if ((srcBlend == 5 && destBlend == 6) || (srcBlend == 2 && destBlend == 1))
                blend = LayerBlend.Alpha;
            else if (srcBlend == 12 && destBlend == 12 && sample.Color.a == 0)
                blend = LayerBlend.UnscaledAdditive;
            else
                return -1;

            var index = blends.IndexOf(blend);
            if (index >= 0)
                return index;

            blends.Add(blend);
            return blends.Count - 1;
        }

        private static Material CreateMaterial(Shader shader, StrAnimationFile animation, Texture2D texture, LayerBlend blend)
        {
            var material = new Material(shader)
            {
                name = $"{animation.name} {blend}",
                mainTexture = animation.Atlas,
                enableInstancing = true
            };
            material.SetTexture("_Frames", texture);
            if (blend == LayerBlend.Alpha)
            {
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            }
            else if (blend == LayerBlend.Additive)
                material.EnableKeyword("MULTIPLY_ALPHA");

            return material;
        }

        private static Mesh CreateFrameMesh(int capacity, int subMeshCount, Vector3 extents)
        {
            var vertices = new Vector3[capacity * 4];
            var triangles = new int[capacity * 6];
            for (var i = 0; i < capacity; i++)
            {
                var v = i * 4;
                vertices[v] = new Vector3(0, 0, i);
                vertices[v + 1] = new Vector3(1, 0, i);
                vertices[v + 2] = new Vector3(0, 1, i);
                vertices[v + 3] = new Vector3(1, 1, i);

                var t = i * 6;
                triangles[t] = v;
                triangles[t + 1] = v + 1;
                triangles[t + 2] = v + 2;
                triangles[t + 3] = v + 1;
                triangles[t + 4] = v + 3;
                triangles[t + 5] = v + 2;
            }

            var mesh = new Mesh
            {
                name = "Animation frame",
                vertices = vertices,
                subMeshCount = subMeshCount,
                bounds = new Bounds(Vector3.zero, extents * 2)
            };
            for (var i = 0; i < subMeshCount; i++)
                mesh.SetTriangles(triangles, i, false);

            return mesh;
        }

        private static void AddQuad(List<Color> pixels, in StrLayerFrame sample, Rect rect, ref Vector3 extents)
        {
            var bounds = new Bounds(sample.GetVertex(0), Vector3.zero);
            for (var i = 0; i < 4; i += 2)
            {
                var a = sample.GetVertex(i);
                var b = sample.GetVertex(i + 1);
                bounds.Encapsulate(a);
                bounds.Encapsulate(b);
                pixels.Add(new Color(a.x, a.y, b.x, b.y));
            }

            var center = bounds.center + sample.Offset;
            var size = new Vector3(Mathf.Abs(center.x), Mathf.Abs(center.y), 0) + bounds.extents;
            extents = Vector3.Max(extents, size);

            pixels.Add(new Color(rect.xMin, rect.yMax, rect.xMax, rect.yMin));
            pixels.Add(sample.Color);
            pixels.Add(new Color(sample.Offset.x, sample.Offset.y, 0, 0));
        }

        private RoEffectAnimationBatcher CreateBatch(RoEffectRenderer effect, Shader shader)
        {
            var animation = effect.Anim;
            var pixels = new List<Color>();
            var runs = new List<MaterialRun>();
            var blends = new List<LayerBlend>(2);
            var frames = new Frame[GetFrameCount(effect)];
            var extents = Vector3.zero;
            var capacity = 0;
            var subMeshCount = 0;
            var quadCount = 0;

            for (var frame = 1; frame < frames.Length; frame++)
            {
                var hasLooped = frame > animation.MaxKey;
                var key = hasLooped ? frame - animation.MaxKey : frame;
                var firstRun = runs.Count;
                var firstQuad = quadCount;
                var run = new MaterialRun { FirstQuad = quadCount };

                for (var i = 0; i < animation.LayerCount; i++)
                {
                    if (!StrLayerFrame.TryEvaluate(animation.Layers[i], key, hasLooped, out var sample))
                        continue;

                    var materialIndex = GetMaterialIndex(blends, sample);
                    if (materialIndex < 0)
                        return null;

                    if (run.QuadCount > 0 && run.MaterialIndex != materialIndex)
                    {
                        runs.Add(run);
                        run = new MaterialRun { FirstQuad = quadCount };
                    }

                    AddQuad(pixels, sample, animation.AtlasRects[sample.TextureIndex], ref extents);
                    run.MaterialIndex = materialIndex;
                    run.QuadCount++;
                    quadCount++;
                }

                if (run.QuadCount > 0)
                    runs.Add(run);

                frames[frame] = new Frame
                {
                    FirstRun = firstRun,
                    RunCount = runs.Count - firstRun
                };

                capacity = Mathf.Max(capacity, quadCount - firstQuad);
                subMeshCount = Mathf.Max(subMeshCount, frames[frame].RunCount);
            }

            var quadsPerRow = (quadCount + MaxTextureSize - 1) / MaxTextureSize;
            var width = quadsPerRow * PixelsPerQuad;
            if (capacity == 0 || width > MaxTextureSize)
                return null;

            var height = (quadCount + quadsPerRow - 1) / quadsPerRow;
            var data = new Color[width * height];
            pixels.CopyTo(data);

            var texture = new Texture2D(width, height, TextureFormat.RGBAFloat, false, true)
            {
                name = animation.name + " Frames",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels(data);
            texture.Apply(false, true);

            var batch = ScriptableObject.CreateInstance<RoEffectAnimationBatcher>();
            batch.name = animation.name + " Batch";
            batch.Animation = animation;
            batch.Frames = frames;
            batch.QuadsPerRow = quadsPerRow;
            batch.Runs = runs.ToArray();
            batch.FrameMesh = CreateFrameMesh(capacity, subMeshCount, extents);
            context.AddObjectToAsset("FrameMesh", batch.FrameMesh);

            batch.Materials = new Material[blends.Count];
            for (var i = 0; i < blends.Count; i++)
            {
                var material = CreateMaterial(shader, animation, texture, blends[i]);
                batch.Materials[i] = material;
                context.AddObjectToAsset(blends[i] == LayerBlend.Additive ? "Material" : blends[i] + "Material", material);
            }

            context.AddObjectToAsset("Batch", batch);
            context.AddObjectToAsset("Frames", texture);
            return batch;
        }
    }
}
