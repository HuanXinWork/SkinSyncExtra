using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using UnityEngine;

namespace SkinSyncExtra
{
    /// <summary>独立复刻 SkinPreviewRenderer 的贴图解码、旋转合成、翅膀/配件/尺寸表加载逻辑，并兼容内存皮肤包与 v1.2.10 无前缀通用贴图名。</summary>
    internal static class ExtraSkinPreviewHelper
    {
        internal enum Category { Body, Head, Wings, Accessories }

        internal struct Entry
        {
            public string PartName;
            public Category Cat;
            public int X;
            public int Y;
            public int ZOrder;
            public bool FlipX;
            public float Rotation;
        }

        internal struct WingPiece
        {
            public int X;
            public int Y;
            public float Rotation;
            public int ZOrder;
        }

        internal struct Pixels
        {
            public int W;
            public int H;
            public byte[] Rgba;
        }

        internal sealed class AccessoryEntry
        {
            public string Id;
            public string Limb;
            public string Sprite;
            public int OffX;
            public int OffY;
            public float Rotation;
            public int ZOrder;
            public bool Enabled;
            public List<SecondaryLimb> SecondaryLimbs;
        }

        internal sealed class SecondaryLimb
        {
            public string Limb;
            public string Sprite;
            public int OffX;
            public int OffY;
            public float Rotation;
            public int ZOrder;
        }

        internal static readonly Entry[] DefaultAssembly =
        {
            new Entry { PartName = "experimentUpArm",     Cat = Category.Body,  X =   1, Y = -11, Rotation = 276f, ZOrder = -50 },
            new Entry { PartName = "experimentDownArm",   Cat = Category.Body,  X =  -2, Y =  -5, Rotation =   2f, ZOrder = -60 },
            new Entry { PartName = "experimentHandB",     Cat = Category.Body,  X =  -1, Y =   2, Rotation =  28f, ZOrder = -40 },
            new Entry { PartName = "experimentThigh",     Cat = Category.Body,  X =  -3, Y =   2, Rotation = 322f, ZOrder = -10 },
            new Entry { PartName = "experimentCrus",      Cat = Category.Body,  X =  -9, Y =   6, Rotation = 281f, ZOrder = -20 },
            new Entry { PartName = "experimentFoot",      Cat = Category.Body,  X = -14, Y =  10, Rotation = 337f, ZOrder = -30 },
            new Entry { PartName = "experimentDownTorso", Cat = Category.Body,  X =   1, Y =  -3, Rotation = 331f, ZOrder =  10 },
            new Entry { PartName = "experimentUpTorso",   Cat = Category.Body,  X =   6, Y = -10, Rotation = 322f, ZOrder =  20 },
            new Entry { PartName = "experimentTail",      Cat = Category.Body,  X =   0, Y =   3, Rotation =   1f, ZOrder =   0 },
            new Entry { PartName = "experimentThigh",     Cat = Category.Body,  X =   2, Y =   1, Rotation =  55f, ZOrder = 100 },
            new Entry { PartName = "experimentCrus",      Cat = Category.Body,  X =   3, Y =   5, Rotation = 316f, ZOrder =  90 },
            new Entry { PartName = "experimentFoot",      Cat = Category.Body,  X =   1, Y =  12, Rotation =  16f, ZOrder =  80 },
            new Entry { PartName = "experimentUpArm",     Cat = Category.Body,  X =   3, Y =  -8, Rotation = 324f, ZOrder = 150 },
            new Entry { PartName = "experimentDownArm",   Cat = Category.Body,  X =   6, Y =  -1, Rotation =  58f, ZOrder = 160 },
            new Entry { PartName = "experimentHandF",     Cat = Category.Body,  X =  12, Y =   2, Rotation =  70f, ZOrder = 170 },
            new Entry { PartName = "wingUL",              Cat = Category.Wings, X =  -2, Y =  -8, Rotation = 314f, ZOrder =   5 },
            new Entry { PartName = "wingDL",              Cat = Category.Wings, X =  -1, Y = -10, Rotation =   0f, ZOrder =   4 },
            new Entry { PartName = "wingUR",              Cat = Category.Wings, X =  -2, Y =  -9, Rotation = 318f, ZOrder =   5 },
            new Entry { PartName = "wingDR",              Cat = Category.Wings, X =   0, Y = -12, Rotation =   0f, ZOrder =   4 },
            new Entry { PartName = "experimentHeadBack",  Cat = Category.Head,  X =  10, Y = -19, Rotation = 347f, ZOrder =  50 },
            new Entry { PartName = "experimentEyeOpen",   Cat = Category.Head,  X =  10, Y = -19, Rotation = 347f, ZOrder =  53 },
        };

        internal static readonly Dictionary<string, int> AccessoryParentByLimb = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            { "Head",      20 },
            { "UpTorso",    7 },
            { "DownTorso",  6 },
            { "Tail",       8 },
            { "UpArmF",    12 }, { "DownArmF", 13 }, { "HandF", 14 },
            { "ThighF",     9 }, { "CrusF",    10 }, { "FootF", 11 },
            { "UpArmB",     0 }, { "DownArmB",  1 }, { "HandB",  2 },
            { "ThighB",     3 }, { "CrusB",     4 }, { "FootB",  5 },
            { "UpArm",     12 }, { "DownArm",  13 }, { "Hand",  14 },
            { "Thigh",      9 }, { "Crus",     10 }, { "Foot",  11 },
        };

        internal static string CategoryDir(Category c)
        {
            switch (c)
            {
                case Category.Body: return "Body";
                case Category.Head: return "Head";
                case Category.Wings: return "Wings";
                case Category.Accessories: return "Accessories";
                default: return "Body";
            }
        }

        /// <summary>剥离原生贴图名前面的小写物种前缀（如 experimentHeadBack -> HeadBack），对齐 SkinSync v1.2.10 通用贴图命名规范。</summary>
        internal static bool TryStripCharacterPrefix(string spriteName, out string stripped)
        {
            stripped = null;
            if (string.IsNullOrEmpty(spriteName)) return false;
            int i = 0;
            while (i < spriteName.Length && char.IsLower(spriteName[i])) i++;
            if (i == 0 || i >= spriteName.Length) return false;
            if (!char.IsUpper(spriteName[i])) return false;
            stripped = spriteName.Substring(i);
            return stripped.Length >= 3;
        }

        internal static Dictionary<string, Vector2Int> LoadBaseSizesForSkin(string skinId, string skinDir)
        {
            SkinSyncBridge.ResolveSkinAssetLocation(skinId, out string resolvedDir, out var pack);
            string effectiveDir = !string.IsNullOrEmpty(skinDir) && !SkinSyncBridge.IsHashLike(skinId) ? skinDir : resolvedDir;
            if (!string.IsNullOrEmpty(effectiveDir) && Directory.Exists(effectiveDir))
            {
                string direct = Path.Combine(effectiveDir, "baseSizes.json");
                if (File.Exists(direct))
                {
                    try { return SkinSyncBridge.ParseBaseSizesContent(File.ReadAllText(direct, Encoding.UTF8)); }
                    catch { }
                }
            }

            var dict = SkinSyncBridge.LoadBaseSizes(skinId);
            if (dict != null && dict.Count > 0) return dict;

            if (pack != null)
            {
                foreach (var kv in pack)
                {
                    if (kv.Key.EndsWith("baseSizes.json", StringComparison.OrdinalIgnoreCase)
                        && kv.Value != null && kv.Value.Length > 0)
                    {
                        return SkinSyncBridge.ParseBaseSizesContent(Encoding.UTF8.GetString(kv.Value));
                    }
                }
            }
            return dict ?? new Dictionary<string, Vector2Int>();
        }

        internal static Dictionary<string, WingPiece> LoadWingsForSkin(string skinId, string skinDir)
        {
            var res = new Dictionary<string, WingPiece>(StringComparer.Ordinal);
            foreach (var e in DefaultAssembly)
            {
                if (e.Cat != Category.Wings) continue;
                res[e.PartName] = new WingPiece { X = e.X, Y = e.Y, Rotation = e.Rotation, ZOrder = e.ZOrder };
            }

            SkinSyncBridge.ResolveSkinAssetLocation(skinId, out string resolvedDir, out var pack);
            string effectiveDir = !string.IsNullOrEmpty(skinDir) && !SkinSyncBridge.IsHashLike(skinId) ? skinDir : resolvedDir;
            string json = null;
            if (!string.IsNullOrEmpty(effectiveDir))
            {
                string path = Path.Combine(effectiveDir, "wings.json");
                if (File.Exists(path))
                {
                    try { json = File.ReadAllText(path); }
                    catch (Exception ex) { ExtraLog.Warning("LoadWingsForSkin 读取失败：" + ex.Message); }
                }
            }

            if (json == null && pack != null)
            {
                foreach (var kv in pack)
                {
                    if (kv.Key.Equals("wings.json", StringComparison.OrdinalIgnoreCase)
                        && kv.Value != null && kv.Value.Length > 0)
                    {
                        json = Encoding.UTF8.GetString(kv.Value);
                        break;
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(json)) return res;

            try
            {
                var raw = JsonConvert.DeserializeObject<RawWingsConfig>(json);
                if (raw != null)
                {
                    ApplyRawWing(res, "wingUL", raw.wingUL, new WingPiece { X = 1, Y = -8, Rotation = 314f, ZOrder = 5 });
                    ApplyRawWing(res, "wingDL", raw.wingDL, new WingPiece { X = 2, Y = -10, Rotation = 0f, ZOrder = 5 });
                    ApplyRawWing(res, "wingUR", raw.wingUR, new WingPiece { X = 1, Y = -9, Rotation = 318f, ZOrder = 5 });
                    ApplyRawWing(res, "wingDR", raw.wingDR, new WingPiece { X = 3, Y = -12, Rotation = 0f, ZOrder = 5 });
                }
            }
            catch (Exception ex)
            {
                ExtraLog.Warning("LoadWingsForSkin 解析失败：" + ex.Message);
            }
            return res;
        }

        internal static List<AccessoryEntry> LoadAccessoriesForSkin(string skinId, string skinDir)
        {
            SkinSyncBridge.ResolveSkinAssetLocation(skinId, out string resolvedDir, out var pack);
            string effectiveDir = !string.IsNullOrEmpty(skinDir) && !SkinSyncBridge.IsHashLike(skinId) ? skinDir : resolvedDir;
            string json = null;
            if (!string.IsNullOrEmpty(effectiveDir))
            {
                string path = Path.Combine(effectiveDir, "accessories.json");
                if (File.Exists(path))
                {
                    try { json = File.ReadAllText(path); }
                    catch (Exception ex) { ExtraLog.Warning("LoadAccessoriesForSkin 读取失败：" + ex.Message); }
                }
            }

            if (json == null && pack != null)
            {
                foreach (var kv in pack)
                {
                    if (kv.Key.Equals("accessories.json", StringComparison.OrdinalIgnoreCase)
                        && kv.Value != null && kv.Value.Length > 0)
                    {
                        json = Encoding.UTF8.GetString(kv.Value);
                        break;
                    }
                }
            }

            var list = new List<AccessoryEntry>();
            if (string.IsNullOrWhiteSpace(json)) return list;

            try
            {
                var raw = JsonConvert.DeserializeObject<List<RawAccEntry>>(json);
                if (raw == null) return list;
                foreach (var r in raw)
                {
                    if (r == null || string.IsNullOrEmpty(r.id) || string.IsNullOrEmpty(r.limb) || string.IsNullOrEmpty(r.sprite))
                        continue;
                    var entry = new AccessoryEntry
                    {
                        Id = r.id,
                        Limb = r.limb,
                        Sprite = r.sprite,
                        OffX = r.offX,
                        OffY = r.offY,
                        Rotation = r.rot,
                        ZOrder = r.z,
                        Enabled = r.enabled,
                    };
                    if (r.secondaryLimbs != null && r.secondaryLimbs.Count > 0)
                    {
                        entry.SecondaryLimbs = new List<SecondaryLimb>(r.secondaryLimbs.Count);
                        foreach (var s in r.secondaryLimbs)
                        {
                            if (s == null || string.IsNullOrEmpty(s.limb) || string.IsNullOrEmpty(s.sprite)) continue;
                            entry.SecondaryLimbs.Add(new SecondaryLimb
                            {
                                Limb = s.limb,
                                Sprite = s.sprite,
                                OffX = s.offX,
                                OffY = s.offY,
                                Rotation = s.rot,
                                ZOrder = s.z,
                            });
                        }
                    }
                    list.Add(entry);
                }
            }
            catch (Exception ex)
            {
                ExtraLog.Warning("LoadAccessoriesForSkin 解析失败：" + ex.Message);
            }
            return list;
        }

        internal static Pixels LoadPng(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return default;
            try
            {
                return LoadPngBytes(File.ReadAllBytes(path), path);
            }
            catch (Exception ex)
            {
                ExtraLog.Warning("LoadPng failed: " + path + " : " + ex.Message);
                return default;
            }
        }

        /// <summary>校验 PNG 字节流宽高上限并解码为左上原点的 RGBA8 字节数组，兼容内存皮肤包。</summary>
        internal static Pixels LoadPngBytes(byte[] bytes, string label)
        {
            var p = new Pixels();
            if (bytes == null || bytes.Length == 0) return p;
            try
            {
                if (!SkinSyncBridge.IsPngDimensionsSafe(bytes, label)) return p;
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Point,
                    hideFlags = HideFlags.HideAndDontSave,
                };
                try
                {
                    if (!ImageConversion.LoadImage(tex, bytes)) return p;
                    p.W = tex.width;
                    p.H = tex.height;
                    Color32[] cols = tex.GetPixels32();
                    p.Rgba = new byte[p.W * p.H * 4];
                    for (int y = 0; y < p.H; y++)
                    {
                        int srcRow = (p.H - 1 - y) * p.W;
                        int dstRow = y * p.W;
                        for (int x = 0; x < p.W; x++)
                        {
                            int s = srcRow + x;
                            int d = (dstRow + x) * 4;
                            var c = cols[s];
                            p.Rgba[d] = c.r;
                            p.Rgba[d + 1] = c.g;
                            p.Rgba[d + 2] = c.b;
                            p.Rgba[d + 3] = c.a;
                        }
                    }
                }
                finally
                {
                    UnityEngine.Object.Destroy(tex);
                }
            }
            catch (Exception ex)
            {
                ExtraLog.Warning("LoadPngBytes failed: " + label + " : " + ex.Message);
            }
            return p;
        }

        /// <summary>将源像素按给定角度与镜像参数最近邻旋转混合到目标画布。</summary>
        internal static void BlitWithRotation(byte[] canvas, int canvasW, int canvasH,
            byte[] src, int srcW, int srcH, int centerX, int centerY, float rotationDeg, bool flipX)
        {
            if (srcW <= 0 || srcH <= 0 || src == null) return;

            float rad = -(rotationDeg * Mathf.Deg2Rad);
            float cosR = Mathf.Cos(rad);
            float sinR = Mathf.Sin(rad);
            float halfW = srcW * 0.5f;
            float halfH = srcH * 0.5f;

            float minDx = float.PositiveInfinity, maxDx = float.NegativeInfinity;
            float minDy = float.PositiveInfinity, maxDy = float.NegativeInfinity;
            float[,] corners =
            {
                { -halfW, -halfH }, { halfW, -halfH },
                { -halfW,  halfH }, { halfW,  halfH },
            };
            for (int i = 0; i < 4; i++)
            {
                float cx = corners[i, 0], cy = corners[i, 1];
                float dx = cx * cosR - cy * sinR;
                float dy = cx * sinR + cy * cosR;
                if (dx < minDx) minDx = dx;
                if (dx > maxDx) maxDx = dx;
                if (dy < minDy) minDy = dy;
                if (dy > maxDy) maxDy = dy;
            }
            int dxStart = Mathf.FloorToInt(centerX + minDx);
            int dyStart = Mathf.FloorToInt(centerY + minDy);
            int dxEnd = Mathf.CeilToInt(centerX + maxDx);
            int dyEnd = Mathf.CeilToInt(centerY + maxDy);

            float invCos = cosR;
            float invSin = -sinR;

            for (int dy = dyStart; dy <= dyEnd; dy++)
            {
                if (dy < 0 || dy >= canvasH) continue;
                float ry = dy - centerY;
                for (int dx = dxStart; dx <= dxEnd; dx++)
                {
                    if (dx < 0 || dx >= canvasW) continue;
                    float rx = dx - centerX;
                    float srcXF = rx * invCos - ry * invSin + halfW;
                    float srcYF = rx * invSin + ry * invCos + halfH;
                    int sx = Mathf.FloorToInt(srcXF);
                    int sy = Mathf.FloorToInt(srcYF);
                    if (sx < 0 || sy < 0 || sx >= srcW || sy >= srcH) continue;
                    if (flipX) sx = srcW - 1 - sx;
                    int sBase = (sy * srcW + sx) * 4;
                    int sa = src[sBase + 3];
                    if (sa == 0) continue;
                    int sr = src[sBase];
                    int sg = src[sBase + 1];
                    int sb = src[sBase + 2];
                    int dBase = (dy * canvasW + dx) * 4;
                    int dr = canvas[dBase];
                    int dg = canvas[dBase + 1];
                    int db = canvas[dBase + 2];
                    int da = canvas[dBase + 3];
                    int dstFactor = (da * (255 - sa) + 127) / 255;
                    int outA = sa + dstFactor;
                    if (outA == 0) continue;
                    int half = outA / 2;
                    canvas[dBase]     = (byte)Mathf.Min(255, (sr * sa + dr * dstFactor + half) / outA);
                    canvas[dBase + 1] = (byte)Mathf.Min(255, (sg * sa + dg * dstFactor + half) / outA);
                    canvas[dBase + 2] = (byte)Mathf.Min(255, (sb * sa + db * dstFactor + half) / outA);
                    canvas[dBase + 3] = (byte)Mathf.Min(255, outA);
                }
            }
        }

        private static void ApplyRawWing(Dictionary<string, WingPiece> map, string key, RawWingPiece raw, WingPiece def)
        {
            if (raw == null)
            {
                map[key] = def;
                return;
            }
            map[key] = new WingPiece
            {
                X = raw.x ?? def.X,
                Y = raw.y ?? def.Y,
                Rotation = raw.rotation ?? def.Rotation,
                ZOrder = raw.zOrder ?? def.ZOrder,
            };
        }

        private sealed class RawWingsConfig
        {
#pragma warning disable CS0649
            public RawWingPiece wingUL;
            public RawWingPiece wingDL;
            public RawWingPiece wingUR;
            public RawWingPiece wingDR;
#pragma warning restore CS0649
        }

        private sealed class RawWingPiece
        {
#pragma warning disable CS0649
            public int? x;
            public int? y;
            public float? rotation;
            public int? zOrder;
#pragma warning restore CS0649
        }

        private sealed class RawAccEntry
        {
#pragma warning disable CS0649
            public string id;
            public string limb;
            public string sprite;
            public int offX;
            public int offY;
            public float rot;
            public List<RawAccSecondary> secondaryLimbs;
#pragma warning restore CS0649
            public int z = 5;
            public bool enabled = true;
        }

        private sealed class RawAccSecondary
        {
#pragma warning disable CS0649
            public string limb;
            public string sprite;
            public int offX;
            public int offY;
            public float rot;
#pragma warning restore CS0649
            public int z = 5;
        }
    }
}
