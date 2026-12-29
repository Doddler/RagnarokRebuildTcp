using System;
using System.Collections.Generic;
using System.Text;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace Assets.Scripts.Sprites
{
    public struct SpriteAtlasRegion
    {
        public int Slice;
        public Vector2 UvScale;
        public Vector2 UvOffset;
        public Vector4 UvClampRect;
    }

    public sealed class SpriteAtlasArray : IDisposable
    {
        public const int SliceSize = 2048;
        public const int DefaultSliceCount = 16;
        public const int MaxSliceCount = 64;
        private const int MaxGrowthPerResize = 4;
        private readonly int _maxSlices;
        //unused atlases linger so a respawn of the same monster reuses the copy
        private const float EvictDelay = 30f;

        private readonly SpriteAtlasBlitter _blitter;
        private Texture _array;
        private Texture2DArray _clearTemplate;
        private TextureFormat _format;
        private bool _formatLocked;
        private readonly int _initialSliceCount;

        private sealed class Shelf
        {
            public int Y;
            public int Height;
            public int X;
        }

        private sealed class Page
        {
            public int Slice;
            public int EntryCount;
            public readonly List<Shelf> Shelves = new();
            public int NextShelfY;
        }

        private sealed class Entry
        {
            public Texture2D Atlas;
            public SpriteAtlasRegion Region;
            public int RefCount;
            public int X, Y, Width, Height;
            public int PendingIndex = -1;
            public float ExpireTime;
        }

        private struct FreeRect
        {
            public int Slice, X, Y, Width, Height;

            public FreeRect(int slice, int x, int y, int width, int height)
            {
                Slice = slice;
                X = x;
                Y = y;
                Width = width;
                Height = height;
            }

            public bool TryMerge(FreeRect next)
            {
                if (Slice != next.Slice) return false;

                if (Y == next.Y && Height == next.Height && X + Width == next.X)
                    Width += next.Width;
                else if (X == next.X && Width == next.Width && Y + Height == next.Y)
                    Height += next.Height;
                else
                    return false;

                return true;
            }
        }

        private readonly List<Page> _pages = new();
        private readonly Dictionary<Texture2D, Entry> _entries = new();
        private readonly Dictionary<TextureFormat, bool> _formatSupport = new();
        private readonly List<FreeRect> _freeRects = new();
        private bool _freeRectsChanged;
        private readonly List<Entry> _pendingEviction = new();
        private float _nextSweep;

        public Texture Texture => _array;
        public int EntryCount => _entries.Count;
        public int RejectedCount { get; private set; }
        public int SliceCount { get; private set; }

        public SpriteAtlasArray(int initialSliceCount = DefaultSliceCount, Shader blitShader = null)
        {
            if (blitShader != null)
                _blitter = new SpriteAtlasBlitter(blitShader);

            var limit = _blitter != null ? SpriteAtlasBlitter.MaxSliceCount : MaxSliceCount;
            _maxSlices = Mathf.Min(limit, SystemInfo.maxTextureArraySlices);
            _initialSliceCount = Mathf.Clamp(initialSliceCount, 1, _maxSlices);
            SliceCount = _initialSliceCount;
            RebuildPages();
        }

        private void RebuildPages()
        {
            _pages.Clear();
            for (var slice = 0; slice < SliceCount; slice++)
                _pages.Add(new Page { Slice = slice });
        }

        public bool TryAdd(Texture2D atlas, out SpriteAtlasRegion region)
        {
            region = default;
            if (atlas == null) return false;

            if (_entries.TryGetValue(atlas, out var existing))
            {
                if (existing.PendingIndex >= 0)
                    RemovePendingEviction(existing);

                existing.RefCount++;
                region = existing.Region;
                return true;
            }

            var format = atlas.format;
            if (!SupportsFormat(format))
            {
                RejectedCount++;
                return false;
            }

            int w = atlas.width, h = atlas.height;
            if (w > SliceSize || h > SliceSize || w < 4 || h < 4)
            {
                RejectedCount++;
                return false;
            }

            if (!EnsureArray(format))
            {
                RejectedCount++;
                return false;
            }

            if (!TryAllocate(w, h, out var slice, out var x, out var y)
                && !TryReclaimOrGrow(w, h, out slice, out x, out y))
            {
                RejectedCount++;
                return false;
            }

            if (_blitter != null)
                _blitter.Blit(_array, slice, new Rect(x, y, w, h), atlas);
            else
                Graphics.CopyTexture(atlas, 0, 0, 0, 0, w, h, _array, slice, 0, x, y);

            const float pageSize = SliceSize;
            const float inset = 0.5f / pageSize; //shader clamps to this rect, replacing the source texture's Clamp wrap
            var entry = new Entry
            {
                Atlas = atlas,
                RefCount = 1,
                X = x, Y = y, Width = w, Height = h,
                Region = new SpriteAtlasRegion
                {
                    Slice = slice,
                    UvScale = new Vector2(w / pageSize, h / pageSize),
                    UvOffset = new Vector2(x / pageSize, y / pageSize),
                    UvClampRect = new Vector4(
                        x / pageSize + inset, y / pageSize + inset,
                        (x + w) / pageSize - inset, (y + h) / pageSize - inset),
                },
            };
            _entries[atlas] = entry;
            _pages[slice].EntryCount++;
            region = entry.Region;
            return true;
        }

        public void Release(Texture2D atlas)
        {
            if (atlas == null) return;
            if (!_entries.TryGetValue(atlas, out var entry) || entry.RefCount == 0) return;
            entry.RefCount--;
            if (entry.RefCount > 0) return;

            entry.ExpireTime = Time.time + EvictDelay;
            entry.PendingIndex = _pendingEviction.Count;
            _pendingEviction.Add(entry);
        }

        private void RemovePendingEviction(Entry entry)
        {
            int lastIndex = _pendingEviction.Count - 1;
            if (entry.PendingIndex != lastIndex)
            {
                var last = _pendingEviction[lastIndex];
                _pendingEviction[entry.PendingIndex] = last;
                last.PendingIndex = entry.PendingIndex;
            }
            _pendingEviction.RemoveAt(lastIndex);
            entry.PendingIndex = -1;
        }

        private Page RemoveEntry(Entry entry)
        {
            RemovePendingEviction(entry);
            _entries.Remove(entry.Atlas);
            var page = _pages[entry.Region.Slice];
            page.EntryCount--;
            return page;
        }

        public void SweepExpired()
        {
            if (_pendingEviction.Count == 0 || Time.time < _nextSweep) return;
            _nextSweep = Time.time + 1f;
            bool emptiedPage = false;

            for (var i = _pendingEviction.Count - 1; i >= 0; i--)
            {
                var entry = _pendingEviction[i];
                if (Time.time < entry.ExpireTime)
                    continue;

                var page = RemoveEntry(entry);
                if (_blitter != null)
                    _blitter.Blit(_array, page.Slice, new Rect(entry.X, entry.Y, entry.Width, entry.Height), null);
                else
                    Graphics.CopyTexture(_clearTemplate, 0, 0, entry.X, entry.Y, entry.Width, entry.Height,
                        _array, entry.Region.Slice, 0, entry.X, entry.Y);

                if (page.EntryCount == 0)
                {
                    page.Shelves.Clear();
                    page.NextShelfY = 0;
                    emptiedPage = true;
                    continue;
                }

                _freeRects.Add(new FreeRect(page.Slice, entry.X, entry.Y, Align4(entry.Width), Align4(entry.Height)));
                _freeRectsChanged = true;
            }

            if (emptiedPage)
                _freeRects.RemoveAll(rect => _pages[rect.Slice].EntryCount == 0);
        }

        private void ResetLayout()
        {
            _entries.Clear();
            _pendingEviction.Clear();
            _freeRects.Clear();
            _freeRectsChanged = false;
            if (SliceCount > _initialSliceCount && _array != null)
            {
                UnityEngine.Object.Destroy(_array);
                _array = null;
                SliceCount = _initialSliceCount;
            }
            else if (_array != null && _blitter != null)
                _blitter.ClearSlices(_array, 0, SliceCount);
            else if (_array != null && _clearTemplate != null)
            {
                for (var slice = 0; slice < SliceCount; slice++)
                    Graphics.CopyTexture(_clearTemplate, 0, 0, _array, slice, 0);
            }
            RebuildPages();
        }

        private bool SupportsFormat(TextureFormat format)
        {
            if (!_formatSupport.TryGetValue(format, out var supported))
            {
                supported = SystemInfo.SupportsTextureFormat(format);
                _formatSupport.Add(format, supported);
            }
            return supported;
        }

        private bool EnsureArray(TextureFormat format)
        {
            if (_formatLocked && format != _format)
                return false;
            if (_array != null)
                return true;

            try
            {
                if (_blitter != null)
                {
                    _format = TextureFormat.RGBA32;
                    _array = _blitter.CreateArray(SliceCount);
                    return _array != null;
                }

                if (_clearTemplate == null)
                {
                    _clearTemplate = CreateArray(format, 1, "RoSpriteAtlasClearTemplate");
                    ClearTemplateToTransparentBlack(_clearTemplate);
                }

                var array = CreateArray(format, SliceCount);
                _array = array;
                array.Apply(false, true);
                for (var slice = 0; slice < SliceCount; slice++)
                    Graphics.CopyTexture(_clearTemplate, 0, 0, _array, slice, 0);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"SpriteAtlasArray: failed to create Texture2DArray ({format}): {e.Message}");
                if (_array != null) { UnityEngine.Object.Destroy(_array); _array = null; }
                if (_clearTemplate != null) { UnityEngine.Object.Destroy(_clearTemplate); _clearTemplate = null; }
                return false;
            }

            _format = format;
            _formatLocked = true;
            return true;
        }

        private static Texture2DArray CreateArray(TextureFormat format, int slices, string name = "RoSpriteAtlasArray")
        {
            return new Texture2DArray(SliceSize, SliceSize, slices, format,
                mipChain: false, linear: false, createUninitialized: true)
            {
                name = name,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
        }

        private static void ClearTemplateToTransparentBlack(Texture2DArray template)
        {
            //zero bytes decode to transparent black in BC formats and RGBA alike
            int size = (int)GraphicsFormatUtility.ComputeMipmapSize(SliceSize, SliceSize, template.graphicsFormat);
            var zeros = new NativeArray<byte>(size, Allocator.Temp, NativeArrayOptions.ClearMemory);
            template.SetPixelData(zeros, 0, 0);
            template.Apply(false, true);
            zeros.Dispose();
        }

        private bool TryReclaimOrGrow(int w, int h, out int slice, out int x, out int y)
        {
            if (MergeFreeRects() && TryAllocate(w, h, out slice, out x, out y))
                return true;

            Entry oldest = null;
            foreach (var entry in _pendingEviction)
            {
                if (entry.Width != w || entry.Height != h) continue;
                if (oldest == null || entry.ExpireTime < oldest.ExpireTime)
                    oldest = entry;
            }

            if (oldest != null)
            {
                RemoveEntry(oldest);
                slice = oldest.Region.Slice;
                x = oldest.X;
                y = oldest.Y;
                return true;
            }

            slice = x = y = 0;
            if (SliceCount >= _maxSlices)
                return false;

            int growth = Mathf.Clamp(SliceCount / 2, 1, MaxGrowthPerResize);
            return Grow(Mathf.Min(SliceCount + growth, _maxSlices)) && TryAllocate(w, h, out slice, out x, out y);
        }

        private bool MergeFreeRects()
        {
            if (!_freeRectsChanged || _freeRects.Count < 2) return false;
            _freeRectsChanged = false;

            // A merge along one axis can make a full edge available along the other.
            int initialCount = _freeRects.Count;
            while (_freeRects.Count > 1)
            {
                int count = _freeRects.Count;
                _freeRects.Sort((a, b) => (a.Slice, a.Y, a.X).CompareTo((b.Slice, b.Y, b.X)));
                MergeAdjacentRects();
                _freeRects.Sort((a, b) => (a.Slice, a.X, a.Y).CompareTo((b.Slice, b.X, b.Y)));
                MergeAdjacentRects();
                if (_freeRects.Count == count) break;
            }
            return _freeRects.Count != initialCount;
        }

        private void MergeAdjacentRects()
        {
            int count = 0;
            var rect = _freeRects[0];
            for (int i = 1; i < _freeRects.Count; i++)
            {
                var next = _freeRects[i];
                if (rect.TryMerge(next)) continue;
                _freeRects[count++] = rect;
                rect = next;
            }
            _freeRects[count++] = rect;
            _freeRects.RemoveRange(count, _freeRects.Count - count);
        }

        private bool Grow(int newCount)
        {
            int oldCount = SliceCount;
            Texture newArray;
            if (_blitter != null)
            {
                newArray = _blitter.CreateArray(newCount, _array, oldCount);
                if (newArray == null)
                    return false;
            }
            else
            {
                newArray = CreateArray(_format, newCount);
                var source = _array.graphicsTexture;
                var destination = newArray.graphicsTexture;
                for (var slice = 0; slice < oldCount; slice++)
                    Graphics.CopyTexture(source, slice, 0, destination, slice, 0);
                for (var slice = oldCount; slice < newCount; slice++)
                    Graphics.CopyTexture(_clearTemplate, 0, 0, newArray, slice, 0);
            }

            UnityEngine.Object.Destroy(_array);
            _array = newArray;
            SliceCount = newCount;

            for (var slice = oldCount; slice < newCount; slice++)
                _pages.Add(new Page { Slice = slice });
            return true;
        }

        private int FindFreeRect(int w, int h)
        {
            int best = -1;
            int bestArea = int.MaxValue;
            for (var i = 0; i < _freeRects.Count; i++)
            {
                var rect = _freeRects[i];
                if (rect.Width < w || rect.Height < h) continue;
                if (rect.Width == w && rect.Height == h) return i;
                int area = rect.Width * rect.Height;
                if (area >= bestArea) continue;
                best = i;
                bestArea = area;
            }
            return best;
        }

        private bool TryAllocate(int w, int h, out int slice, out int x, out int y)
        {
            int width = Align4(w), height = Align4(h);
            int index = FindFreeRect(width, height);
            if (index >= 0)
            {
                var rect = _freeRects[index];
                _freeRects.RemoveAt(index);
                slice = rect.Slice; x = rect.X; y = rect.Y;

                if (rect.Width == width && rect.Height == height) return true;

                // Keep the remaining space to the right and above the new texture.
                _freeRectsChanged = true;
                if (rect.Width > width)
                    _freeRects.Add(new FreeRect(slice, x + width, y, rect.Width - width, height));
                if (rect.Height > height)
                    _freeRects.Add(new FreeRect(slice, x, y + height, rect.Width, rect.Height - height));
                return true;
            }

            int potH = NextPot(height);

            //exact-height shelf, earliest slice
            for (var p = 0; p < _pages.Count; p++)
            {
                var page = _pages[p];
                for (var s = 0; s < page.Shelves.Count; s++)
                {
                    var shelf = page.Shelves[s];
                    if (shelf.Height != potH) continue;
                    if (shelf.X + w > SliceSize) continue;
                    return PlaceInShelf(page, shelf, w, out slice, out x, out y);
                }
            }

            //best-fit reuse of a taller shelf when height waste stays under half
            if (FindBestShelf(w, potH, potH * 2, out var bestPage, out var bestShelf))
                return PlaceInShelf(bestPage, bestShelf, w, out slice, out x, out y);

            //new exact-height shelf, earliest slice with vertical room
            for (var p = 0; p < _pages.Count; p++)
            {
                var page = _pages[p];
                if (page.NextShelfY + potH > SliceSize) continue;
                var shelf = new Shelf { Y = page.NextShelfY, Height = potH, X = 0 };
                page.Shelves.Add(shelf);
                page.NextShelfY = Align4(page.NextShelfY + potH);
                return PlaceInShelf(page, shelf, w, out slice, out x, out y);
            }

            //last resort: any taller shelf, smallest first
            if (FindBestShelf(w, potH, int.MaxValue, out bestPage, out bestShelf))
                return PlaceInShelf(bestPage, bestShelf, w, out slice, out x, out y);

            slice = x = y = 0;
            return false;
        }

        private bool FindBestShelf(int w, int minHeight, int maxHeight, out Page bestPage, out Shelf bestShelf)
        {
            bestPage = null;
            bestShelf = null;
            var bestHeight = int.MaxValue;
            for (var p = 0; p < _pages.Count; p++)
            {
                var page = _pages[p];
                for (var s = 0; s < page.Shelves.Count; s++)
                {
                    var shelf = page.Shelves[s];
                    if (shelf.Height <= minHeight || shelf.Height > maxHeight) continue;
                    if (shelf.X + w > SliceSize) continue;
                    if (shelf.Height >= bestHeight) continue;
                    bestHeight = shelf.Height;
                    bestPage = page;
                    bestShelf = shelf;
                }
            }
            return bestShelf != null;
        }

        private static bool PlaceInShelf(Page page, Shelf shelf, int w, out int slice, out int x, out int y)
        {
            slice = page.Slice; x = shelf.X; y = shelf.Y;
            shelf.X = Align4(shelf.X + w);
            return true;
        }

        private static int Align4(int v) => (v + 3) & ~3;

        private static int NextPot(int v)
        {
            var p = 4;
            while (p < v) p <<= 1;
            return p;
        }

        public string DumpOccupancy()
        {
            var sb = new StringBuilder();
            int referencedCount = _entries.Count - _pendingEviction.Count;
            sb.AppendLine($"SpriteAtlasArray: {_entries.Count} atlases ({referencedCount} referenced, {_pendingEviction.Count} pending eviction) in {SliceCount}/{_maxSlices} slices, {RejectedCount} rejected, {_freeRects.Count} free rects, format={_format}");
            foreach (var page in _pages)
            {
                if (page.Shelves.Count == 0) continue;
                sb.AppendLine($"  slice {page.Slice}: {page.Shelves.Count} shelves, used {page.NextShelfY}/{SliceSize} rows");
            }
            return sb.ToString();
        }

        public void Dispose()
        {
            _blitter?.Dispose();
            if (_array != null)
            {
                UnityEngine.Object.Destroy(_array);
                _array = null;
            }
            if (_clearTemplate != null)
            {
                UnityEngine.Object.Destroy(_clearTemplate);
                _clearTemplate = null;
            }
            _entries.Clear();
            _pendingEviction.Clear();
            _freeRects.Clear();
            _pages.Clear();
        }
    }
}
