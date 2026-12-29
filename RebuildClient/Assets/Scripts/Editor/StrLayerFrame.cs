using Assets.Scripts.Objects;
using UnityEngine;

namespace Assets.Scripts.Editor
{
    internal readonly struct StrLayerFrame
    {
        public readonly int TextureIndex;
        public readonly Vector3 Offset;
        public readonly Color Color;

        private readonly StrAnimationEntry from;
        private readonly StrAnimationEntry to;
        private readonly int delta;
        private readonly float angle;

        public int SourceBlend => (int)from.SrcAlpha;
        public int DestinationBlend => (int)from.DstAlpha;

        private StrLayerFrame(StrLayer layer, StrAnimationEntry from, StrAnimationEntry to, int delta)
        {
            this.from = from;
            this.to = to;
            this.delta = delta;

            var pos = from.Position;
            angle = from.Angle;
            Color = from.Color;
            var frameId = (int)from.Aniframe;

            if (to != null)
            {
                pos += to.Position * delta;
                angle += to.Angle * delta;
                Color += to.Color * delta;

                frameId = to.Anitype switch
                {
                    1 => Mathf.FloorToInt(from.Aniframe + to.Aniframe * delta),
                    2 => Mathf.FloorToInt(Mathf.Min(from.Aniframe + to.Delay * delta, layer.TextureCount - 1)),
                    3 => Mathf.FloorToInt((from.Aniframe + to.Delay * delta) % layer.TextureCount),
                    4 => Mathf.FloorToInt((from.Aniframe - to.Delay * delta) % layer.TextureCount),
                    _ => 0
                };
            }

            TextureIndex = layer.Textures[frameId];
            Offset = new Vector3((pos.x - 320f) / 50f, -(pos.y - 320f) / 50f, 0);
        }

        public Vector3 GetVertex(int index)
        {
            var point = from.XY[index];
            if (to != null)
                point += to.XY[index] * delta;

            return VectorHelper.Rotate(point, -angle * Mathf.Deg2Rad) / 50f;
        }

        public static bool TryEvaluate(StrLayer layer, int frame, bool hasLooped, out StrLayerFrame result)
        {
            result = default;
            var startAnim = -1;
            var nextAnim = -1;
            var lastAnim = -1;
            var lastFrame = 0;
            var lastSource = 0;

            for (var i = 0; i < layer.AnimationCount; i++)
            {
                var key = layer.Animations[i];
                lastFrame = Mathf.Max(lastFrame, key.Frame);
                if (key.Type == 0)
                {
                    lastSource = Mathf.Max(lastSource, key.Frame);
                    lastAnim = i;
                    if (key.Frame < frame)
                        startAnim = i;
                }
                else if (key.Type == 1 && key.Frame < frame)
                    nextAnim = i;
            }

            if (startAnim < 0 || (nextAnim < 0 && lastFrame < frame))
            {
                if (!hasLooped || lastAnim <= 0 || lastFrame != lastSource)
                    return false;

                result = new StrLayerFrame(layer, layer.Animations[lastAnim], null, 0);
                return true;
            }

            var from = layer.Animations[startAnim];
            var to = nextAnim >= 0 ? layer.Animations[nextAnim] : null;
            if (to != null && (nextAnim != startAnim + 1 || to.Frame != from.Frame))
            {
                if (lastSource <= from.Frame)
                    return false;

                to = null;
            }

            result = new StrLayerFrame(layer, from, to, frame - from.Frame);
            return true;
        }
    }
}
