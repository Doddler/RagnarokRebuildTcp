using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Assets.Scripts.Sprites
{
    internal sealed class SpriteAtlasBlitter : IDisposable
    {
        public const int MaxSliceCount = 8;

        private readonly Material _material;
        private readonly MaterialPropertyBlock _properties = new();
        private readonly CommandBuffer _commands = new() { name = "Sprite Atlas Blit" };

        public SpriteAtlasBlitter(Shader shader)
        {
            _material = new Material(shader);
        }

        public RenderTexture CreateArray(int count, Texture source = null, int oldCount = 0)
        {
            const int size = SpriteAtlasArray.SliceSize;
            var array = new RenderTexture(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                name = "RoSpriteAtlasArray",
                dimension = TextureDimension.Tex2DArray,
                volumeDepth = count,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            if (!array.Create())
            {
                UnityEngine.Object.Destroy(array);
                return null;
            }

            if (source != null)
            {
                _properties.SetTexture("_Slices", source);
                for (var slice = 0; slice < oldCount; slice++)
                {
                    _commands.SetRenderTarget(array, 0, CubemapFace.Unknown, slice);
                    _properties.SetInteger("_Slice", slice);
                    CoreUtils.DrawFullScreen(_commands, _material, _properties, 1);
                }
            }

            ClearSlices(array, oldCount, count);
            return array;
        }

        public void ClearSlices(Texture array, int start, int count)
        {
            for (var slice = start; slice < count; slice++)
            {
                _commands.SetRenderTarget(array, 0, CubemapFace.Unknown, slice);
                _commands.ClearRenderTarget(false, true, Color.clear);
            }
            Execute();
        }

        public void Blit(Texture array, int slice, Rect region, Texture2D atlas)
        {
            _commands.SetRenderTarget(array, 0, CubemapFace.Unknown, slice);
            _commands.SetViewport(region);
            if (atlas != null)
            {
                _properties.SetTexture("_Atlas", atlas);
                _properties.SetVector("_Origin", new Vector4(region.x, region.y, 0, 0));
                CoreUtils.DrawFullScreen(_commands, _material, _properties, 0);
            }
            else
                CoreUtils.DrawFullScreen(_commands, _material, null, 2);

            Execute();
        }

        private void Execute()
        {
            Graphics.ExecuteCommandBuffer(_commands);
            _commands.Clear();
            _properties.Clear();
        }

        public void Dispose()
        {
            _commands.Release();
            UnityEngine.Object.Destroy(_material);
        }
    }
}
