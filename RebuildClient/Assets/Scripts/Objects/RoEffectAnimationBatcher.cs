using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Assets.Scripts.Objects
{
    public class RoEffectAnimationBatcher : ScriptableObject
    {
        [Serializable]
        public struct Frame
        {
            public int FirstRun;
            public int RunCount;
        }

        [Serializable]
        public struct MaterialRun
        {
            public int MaterialIndex;
            public int FirstQuad;
            public int QuadCount;
        }

        public StrAnimationFile Animation;
        public Material[] Materials;
        public Mesh FrameMesh;
        public Frame[] Frames;
        public MaterialRun[] Runs;
        public int QuadsPerRow;

        private static readonly int FrameOrigin = Shader.PropertyToID("_FrameOrigin");

        private MaterialPropertyBlock propBlock;
        private List<Material> frameMaterials;

        public static int GetFrameCount(RoEffectRenderer effect)
        {
            return effect.Anim.MaxKey * (effect.IsLoop ? 2 : 1) + 1;
        }

        public static bool SupportsPlayback(RoEffectRenderer effect)
        {
            if (effect.UseZTest || effect.LoopDelay != 0 || (effect.RandomStart && !effect.IsLoop))
                return false;

            if (effect.gameObject.layer != 0 || !effect.TryGetComponent<SortingGroup>(out var group) || !group.enabled)
                return false;

            return !effect.TryGetComponent<Renderer>(out _) && !effect.TryGetComponent<MeshFilter>(out _);
        }

        internal MeshRenderer CreateFrameRenderer(RoEffectRenderer effect)
        {
            if (!RoEffectBatchingFeature.IsEnabled() || !SupportsPlayback(effect))
                return null;

            if (Animation != effect.Anim || Frames.Length != GetFrameCount(effect))
                return null;

            if (!SystemInfo.supportsInstancing || !SystemInfo.SupportsTextureFormat(TextureFormat.RGBAFloat)
                || !Materials[0].shader.isSupported)
                return null;

            var go = effect.gameObject;
            go.AddComponent<MeshFilter>().sharedMesh = FrameMesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.enabled = false;
            renderer.sharedMaterial = Materials[0];
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            return renderer;
        }

        internal void ShowFrame(MeshRenderer renderer, int frame, bool hasLooped)
        {
            var range = Frames[hasLooped ? frame + Animation.MaxKey : frame];
            renderer.enabled = range.RunCount > 0;
            if (range.RunCount == 0)
                return;

            propBlock ??= new MaterialPropertyBlock();
            if (Materials.Length == 1)
            {
                SetFrameOrigin(Runs[range.FirstRun]);
                renderer.SetPropertyBlock(propBlock);
                return;
            }

            frameMaterials ??= new List<Material>(FrameMesh.subMeshCount);
            frameMaterials.Clear();
            for (var i = 0; i < range.RunCount; i++)
                frameMaterials.Add(Materials[Runs[range.FirstRun + i].MaterialIndex]);

            renderer.SetSharedMaterials(frameMaterials);
            for (var i = 0; i < range.RunCount; i++)
            {
                SetFrameOrigin(Runs[range.FirstRun + i]);
                renderer.SetPropertyBlock(propBlock, i);
            }
        }

        private void SetFrameOrigin(in MaterialRun run)
        {
            propBlock.SetVector(FrameOrigin, new Vector4(run.FirstQuad, run.QuadCount, QuadsPerRow, 0));
        }
    }
}
