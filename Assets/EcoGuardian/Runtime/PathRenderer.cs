using System;
using System.Collections.Generic;
using UnityEngine;
using EcoGuardian.Core;

namespace EcoGuardian
{
    /// <summary>
    /// Bakes continuous, rounded organic dirt trails and Stage 2 forest stream into smooth RGBA textures
    /// so corners and route intersections have zero seams, gaps, or sharp rectangle artifacts.
    /// Also draws the animated red dashed path-direction overlay during the Prepare phase.
    /// </summary>
    public sealed class PathRenderer
    {
        struct Segment
        {
            public Vector2 a, b;
        }

        struct DashSample
        {
            public Vector2 pos;
            public float angleDeg;
            public float arcLen;
        }

        int cachedStage = -1;
        float boardW, boardH;
        Texture2D trailTex;
        Texture2D streamTex;
        readonly List<List<Vector2>> smoothedRoutes = new List<List<Vector2>>();
        readonly List<List<DashSample>> dashRoutes = new List<List<DashSample>>();
        readonly List<Vector2> streamSamples = new List<Vector2>();

        const int BakeScale = 2; // 1120x616 board -> 560x308 smooth bilinear SDF texture

        public void EnsureStage(Level level, float cell)
        {
            if (level == null) return;
            float w = cell * 20f;
            float h = cell * 11f;
            if (cachedStage == level.index && trailTex != null && Mathf.Abs(boardW - w) < 0.1f) return;

            cachedStage = level.index;
            boardW = w;
            boardH = h;
            smoothedRoutes.Clear();
            dashRoutes.Clear();
            streamSamples.Clear();

            var trailSegments = new List<Segment>();
            foreach (var route in level.routes)
            {
                var raw = new List<Vector2>(route.points.Count);
                for (int i = 0; i < route.points.Count; i++)
                {
                    var pt = route.points[i];
                    raw.Add(new Vector2((pt.x + 0.5f) * cell, (pt.y + 0.5f) * cell));
                }
                var smooth = BuildFilletedPolyline(raw, cell * 0.42f, 10);
                smoothedRoutes.Add(smooth);
                for (int i = 1; i < smooth.Count; i++)
                    trailSegments.Add(new Segment { a = smooth[i - 1], b = smooth[i] });

                dashRoutes.Add(ResampleByArcLength(smooth, 6f));
            }

            if (trailTex != null) UnityEngine.Object.Destroy(trailTex);
            trailTex = BakeTrailTexture(Mathf.RoundToInt(w / BakeScale), Mathf.RoundToInt(h / BakeScale), trailSegments, cell);

            if (streamTex != null) { UnityEngine.Object.Destroy(streamTex); streamTex = null; }
            if (level.index == 2)
            {
                var rawStream = new List<Vector2>
                {
                    new Vector2((-0.8f + 0.5f) * cell, (6.2f + 0.5f) * cell),
                    new Vector2((2.4f + 0.5f) * cell, (6.4f + 0.5f) * cell),
                    new Vector2((5.5f + 0.5f) * cell, (8.2f + 0.5f) * cell),
                    new Vector2((10.5f + 0.5f) * cell, (9.3f + 0.5f) * cell),
                    new Vector2((15.5f + 0.5f) * cell, (9.8f + 0.5f) * cell)
                };
                var smoothStream = BuildFilletedPolyline(rawStream, cell * 0.95f, 12);
                var streamSegs = new List<Segment>();
                for (int i = 1; i < smoothStream.Count; i++)
                    streamSegs.Add(new Segment { a = smoothStream[i - 1], b = smoothStream[i] });
                streamTex = BakeStreamTexture(Mathf.RoundToInt(w / BakeScale), Mathf.RoundToInt(h / BakeScale), streamSegs);

                var resampled = ResampleByArcLength(smoothStream, 48f);
                foreach (var s in resampled) streamSamples.Add(s.pos);
            }
        }

        public void DrawStream(Rect localBounds, float time, Texture2D softCircle)
        {
            if (streamTex == null) return;
            GUI.color = Color.white;
            GUI.DrawTexture(localBounds, streamTex, ScaleMode.StretchToFill);

            if (softCircle != null && streamSamples.Count > 1)
            {
                for (int i = 0; i < streamSamples.Count; i++)
                {
                    float shimmer = 0.5f + 0.5f * Mathf.Sin(time * 3.1f - i * 0.9f);
                    float sz = 14f + shimmer * 8f;
                    var p = streamSamples[i];
                    GUI.color = new Color(0.62f, 0.95f, 0.98f, 0.14f + shimmer * 0.22f);
                    GUI.DrawTexture(new Rect(p.x - sz * 0.5f, p.y - sz * 0.5f, sz, sz), softCircle);
                }
                GUI.color = Color.white;
            }
        }

        public void DrawTrails(Rect localBounds)
        {
            if (trailTex == null) return;
            GUI.color = Color.white;
            GUI.DrawTexture(localBounds, trailTex, ScaleMode.StretchToFill);
        }

        /// <summary>
        /// Renders an animated red dashed route-direction overlay along all smoothed enemy trails
        /// during the preparation phase, clearly communicating spawn-to-Mother-Tree paths.
        /// </summary>
        public void DrawPrepareRouteOverlay(float time, float alphaScale = 1f)
        {
            if (alphaScale <= 0.01f) return;
            const float period = 28f;
            float scroll = time * 46f;
            var white = Texture2D.whiteTexture;

            for (int r = 0; r < dashRoutes.Count; r++)
            {
                var samples = dashRoutes[r];
                for (int i = 0; i < samples.Count; i++)
                {
                    var s = samples[i];
                    float phase = Repeat(s.arcLen - scroll, period);
                    bool drawDash = phase < 12f;
                    bool drawChevron = i > 2 && i < samples.Count - 2 && Repeat(s.arcLen - scroll, 136f) < 6f;

                    if (drawDash)
                    {
                        float pulse = 0.72f + 0.28f * Mathf.Sin(time * 4.5f - s.arcLen * 0.025f);
                        var old = GUI.matrix;
                        GUIUtility.RotateAroundPivot(s.angleDeg, s.pos);
                        GUI.color = new Color(0.18f, 0.04f, 0.04f, 0.45f * alphaScale);
                        GUI.DrawTexture(new Rect(s.pos.x - 4.5f, s.pos.y - 3.0f, 9f, 6f), white);
                        GUI.color = new Color(0.95f, 0.28f, 0.22f, 0.78f * pulse * alphaScale);
                        GUI.DrawTexture(new Rect(s.pos.x - 3.5f, s.pos.y - 1.8f, 7f, 3.6f), white);
                        GUI.matrix = old;
                    }

                    if (drawChevron)
                    {
                        var old = GUI.matrix;
                        GUIUtility.RotateAroundPivot(s.angleDeg, s.pos);
                        // Subtle crisp forward arrow tip
                        GUIUtility.RotateAroundPivot(32f, s.pos + new Vector2(4f, 0f));
                        GUI.color = new Color(1f, 0.48f, 0.36f, 0.88f * alphaScale);
                        GUI.DrawTexture(new Rect(s.pos.x - 4f, s.pos.y - 1.5f, 8f, 3f), white);
                        GUI.matrix = old;

                        GUIUtility.RotateAroundPivot(s.angleDeg, s.pos);
                        GUIUtility.RotateAroundPivot(-32f, s.pos + new Vector2(4f, 0f));
                        GUI.color = new Color(1f, 0.48f, 0.36f, 0.88f * alphaScale);
                        GUI.DrawTexture(new Rect(s.pos.x - 4f, s.pos.y - 1.5f, 8f, 3f), white);
                        GUI.matrix = old;
                    }
                }
            }
            GUI.color = Color.white;
        }

        public static V PortalGridPos(Route route)
        {
            if (route == null || route.points.Count == 0) return new V(0.5f, 5f);
            return new V(Mathf.Clamp(route.points[0].x + 0.55f, 0.25f, 18.75f), Mathf.Clamp(route.points[0].y + 0.1f, 0.4f, 9.6f));
        }

        public void DrawSpawnPortals(Level level, Texture2D propsSheet, GuardianVfx vfx, Func<V, Vector2> toScreen, float time, GUIStyle arrowStyle, int hoveredPortal = -1, bool showPreviewCue = false)
        {
            for (int i = 0; i < level.routes.Count; i++)
            {
                var route = level.routes[i];
                if (route.points.Count < 2) continue;
                V entry = PortalGridPos(route);
                var p = toScreen(entry);
                bool hovered = i == hoveredPortal;
                if (hovered || showPreviewCue)
                {
                    float ringPulse = 0.5f + 0.5f * Mathf.Sin(time * 5.2f + i);
                    Color ringCol = hovered ? new Color(1f, 0.85f, 0.42f, 0.96f) : new Color(0.98f, 0.45f, 0.34f, 0.42f + ringPulse * 0.35f);
                    vfx.DrawCrispRing(p, hovered ? 36f : 31f + ringPulse * 3f, ringCol, !hovered);
                }
                if (propsSheet != null)
                {
                    vfx.DrawContactShadow(new Vector2(p.x, p.y + 13f), 58f, 20f, 0.50f);
                    GUI.DrawTextureWithTexCoords(new Rect(p.x - 30, p.y - 36, 60, 60), propsSheet, new Rect(0.5f, 0f, 0.25f, 0.5f));
                }
                float pulse = 0.55f + 0.45f * Mathf.Sin(time * 4.5f);
                var old = arrowStyle.normal.textColor;
                arrowStyle.normal.textColor = hovered ? new Color(1f, 0.88f, 0.45f, 1f) : new Color(0.98f, 0.46f, 0.32f, pulse);
                string arrow = route.points[0].y < 0 ? "▼" : route.points[0].y > 10 ? "▲" : "▶";
                GUI.Label(new Rect(p.x - 16, p.y - 10, 32, 24), arrow, arrowStyle);
                arrowStyle.normal.textColor = old;
            }
        }

        public void Dispose()
        {
            if (trailTex != null) { UnityEngine.Object.Destroy(trailTex); trailTex = null; }
            if (streamTex != null) { UnityEngine.Object.Destroy(streamTex); streamTex = null; }
        }

        static float Repeat(float value, float length)
        {
            float m = value % length;
            return m < 0f ? m + length : m;
        }

        static List<Vector2> BuildFilletedPolyline(List<Vector2> pts, float maxRadius, int subdivisions)
        {
            var result = new List<Vector2>();
            if (pts.Count < 2) return pts;
            result.Add(pts[0]);

            for (int i = 1; i < pts.Count - 1; i++)
            {
                Vector2 prev = pts[i - 1];
                Vector2 curr = pts[i];
                Vector2 next = pts[i + 1];

                Vector2 dIn = curr - prev;
                Vector2 dOut = next - curr;
                float lenIn = dIn.magnitude;
                float lenOut = dOut.magnitude;
                if (lenIn < 1e-3f || lenOut < 1e-3f) continue;

                float r = Mathf.Min(maxRadius, lenIn * 0.46f, lenOut * 0.46f);
                Vector2 p0 = curr - (dIn / lenIn) * r;
                Vector2 p2 = curr + (dOut / lenOut) * r;

                result.Add(p0);
                for (int s = 1; s < subdivisions; s++)
                {
                    float t = s / (float)subdivisions;
                    float u = 1f - t;
                    result.Add(u * u * p0 + 2f * u * t * curr + t * t * p2);
                }
                result.Add(p2);
            }

            result.Add(pts[pts.Count - 1]);
            return result;
        }

        static List<DashSample> ResampleByArcLength(List<Vector2> poly, float step)
        {
            var samples = new List<DashSample>();
            if (poly.Count < 2) return samples;
            float total = 0f;
            float nextSample = 0f;

            for (int i = 1; i < poly.Count; i++)
            {
                Vector2 a = poly[i - 1];
                Vector2 b = poly[i];
                Vector2 delta = b - a;
                float len = delta.magnitude;
                if (len < 1e-4f) continue;
                float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;

                while (nextSample <= total + len)
                {
                    float t = Mathf.Clamp01((nextSample - total) / len);
                    samples.Add(new DashSample
                    {
                        pos = Vector2.Lerp(a, b, t),
                        angleDeg = angle,
                        arcLen = nextSample
                    });
                    nextSample += step;
                }
                total += len;
            }
            return samples;
        }

        static Texture2D BakeTrailTexture(int texW, int texH, List<Segment> segments, float cell)
        {
            var tex = new Texture2D(texW, texH, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[texW * texH];
            if (segments.Count == 0)
            {
                tex.SetPixels32(pixels);
                tex.Apply();
                return tex;
            }

            float halfCore = 14.5f;
            float halfMid = 19.5f;
            float halfEdge = 25.0f;
            float halfShadow = 31.0f;

            for (int py = 0; py < texH; py++)
            {
                // Unity SetPixels32 y=0 is bottom; GUI.DrawTexture expects top-left visually
                float wy = (texH - 1 - py + 0.5f) * BakeScale;
                for (int px = 0; px < texW; px++)
                {
                    float wx = (px + 0.5f) * BakeScale;
                    float minDistSq = float.MaxValue;
                    for (int s = 0; s < segments.Count; s++)
                    {
                        float d2 = DistToSegmentSq(wx, wy, segments[s].a, segments[s].b);
                        if (d2 < minDistSq) minDistSq = d2;
                    }

                    if (minDistSq > (halfShadow + 6f) * (halfShadow + 6f)) continue;

                    float dist = Mathf.Sqrt(minDistSq);
                    float edgeNoise = (ValueNoise(wx * 0.045f, wy * 0.045f) - 0.5f) * 4.4f
                                    + (ValueNoise(wx * 0.13f + 17f, wy * 0.13f + 9f) - 0.5f) * 2.0f;
                    float d = dist + edgeNoise;

                    if (d > halfShadow) continue;

                    float grit = ValueNoise(wx * 0.19f + 41f, wy * 0.19f + 23f);
                    float macro = ValueNoise(wx * 0.03f + 5f, wy * 0.03f + 11f);
                    float pebble = ValueNoise(wx * 0.34f + 7f, wy * 0.34f + 3f);

                    Color col;
                    if (d <= halfCore)
                    {
                        // Sun-warmed packed ochre dirt trail with subtle worn cart track shading
                        float centerWear = 1f - Mathf.Clamp01(d / halfCore);
                        col = Color.Lerp(
                            new Color(0.50f, 0.42f, 0.28f, 0.96f),
                            new Color(0.60f, 0.51f, 0.34f, 0.97f),
                            centerWear * 0.55f + (macro - 0.5f) * 0.45f
                        );
                        col.r += (grit - 0.5f) * 0.055f;
                        col.g += (grit - 0.5f) * 0.048f;
                        col.b += (grit - 0.5f) * 0.035f;
                        if (pebble > 0.87f)
                        {
                            col = Color.Lerp(col, new Color(0.40f, 0.35f, 0.25f, 0.98f), 0.35f);
                        }
                    }
                    else if (d <= halfMid)
                    {
                        float t = (d - halfCore) / (halfMid - halfCore);
                        Color inner = new Color(0.50f, 0.42f, 0.28f, 0.96f);
                        Color outer = new Color(0.32f, 0.27f, 0.18f, 0.92f);
                        col = Color.Lerp(inner, outer, t);
                        col.r += (grit - 0.5f) * 0.04f;
                        col.g += (grit - 0.5f) * 0.04f;
                    }
                    else if (d <= halfEdge)
                    {
                        // Soft earthy mossy border blending into forest floor
                        float t = (d - halfMid) / (halfEdge - halfMid);
                        Color border = new Color(0.24f, 0.22f, 0.15f, 0.86f);
                        Color moss = new Color(0.11f, 0.17f, 0.12f, 0.48f);
                        col = Color.Lerp(border, moss, t);
                    }
                    else
                    {
                        float t = Mathf.Clamp01((d - halfEdge) / (halfShadow - halfEdge));
                        col = new Color(0.05f, 0.09f, 0.07f, (1f - t) * 0.45f);
                    }

                    pixels[py * texW + px] = new Color32(
                        (byte)Mathf.Clamp(col.r * 255f, 0, 255),
                        (byte)Mathf.Clamp(col.g * 255f, 0, 255),
                        (byte)Mathf.Clamp(col.b * 255f, 0, 255),
                        (byte)Mathf.Clamp(col.a * 255f, 0, 255)
                    );
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }

        static Texture2D BakeStreamTexture(int texW, int texH, List<Segment> segments)
        {
            var tex = new Texture2D(texW, texH, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[texW * texH];
            if (segments.Count == 0)
            {
                tex.SetPixels32(pixels);
                tex.Apply();
                return tex;
            }

            const float halfCore = 9.5f;
            const float halfWater = 15.5f;
            const float halfBank = 22.0f;

            for (int py = 0; py < texH; py++)
            {
                float wy = (texH - 1 - py + 0.5f) * BakeScale;
                for (int px = 0; px < texW; px++)
                {
                    float wx = (px + 0.5f) * BakeScale;
                    float minDistSq = float.MaxValue;
                    for (int s = 0; s < segments.Count; s++)
                    {
                        float d2 = DistToSegmentSq(wx, wy, segments[s].a, segments[s].b);
                        if (d2 < minDistSq) minDistSq = d2;
                    }
                    if (minDistSq > (halfBank + 6f) * (halfBank + 6f)) continue;

                    float dist = Mathf.Sqrt(minDistSq);
                    float wave = (ValueNoise(wx * 0.055f + 3f, wy * 0.055f + 8f) - 0.5f) * 3.8f;
                    float d = dist + wave;
                    if (d > halfBank) continue;

                    float ripple = ValueNoise(wx * 0.14f, wy * 0.14f);
                    Color col;
                    if (d <= halfCore)
                    {
                        float t = d / halfCore;
                        col = Color.Lerp(
                            new Color(0.26f, 0.66f, 0.72f, 0.88f),
                            new Color(0.14f, 0.42f, 0.50f, 0.84f),
                            t
                        );
                        col += new Color(0.05f, 0.08f, 0.09f, 0f) * (ripple - 0.5f);
                    }
                    else if (d <= halfWater)
                    {
                        float t = (d - halfCore) / (halfWater - halfCore);
                        col = Color.Lerp(
                            new Color(0.14f, 0.42f, 0.50f, 0.84f),
                            new Color(0.06f, 0.20f, 0.23f, 0.68f),
                            t
                        );
                    }
                    else
                    {
                        float t = Mathf.Clamp01((d - halfWater) / (halfBank - halfWater));
                        col = new Color(0.05f, 0.11f, 0.10f, (1f - t) * 0.48f);
                    }

                    pixels[py * texW + px] = new Color32(
                        (byte)Mathf.Clamp(col.r * 255f, 0, 255),
                        (byte)Mathf.Clamp(col.g * 255f, 0, 255),
                        (byte)Mathf.Clamp(col.b * 255f, 0, 255),
                        (byte)Mathf.Clamp(col.a * 255f, 0, 255)
                    );
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }

        static float DistToSegmentSq(float px, float py, Vector2 a, Vector2 b)
        {
            float dx = b.x - a.x;
            float dy = b.y - a.y;
            float lenSq = dx * dx + dy * dy;
            float t = lenSq < 1e-6f ? 0f : Mathf.Clamp01(((px - a.x) * dx + (py - a.y) * dy) / lenSq);
            float cx = a.x + dx * t - px;
            float cy = a.y + dy * t - py;
            return cx * cx + cy * cy;
        }

        static float Hash2D(int x, int y)
        {
            unchecked
            {
                int n = x * 374761393 + y * 668265263;
                n = (n ^ (n >> 13)) * 1274126177;
                n ^= (n >> 16);
                return (n & 0x7fffffff) / (float)0x7fffffff;
            }
        }

        static float ValueNoise(float x, float y)
        {
            int ix = Mathf.FloorToInt(x);
            int iy = Mathf.FloorToInt(y);
            float fx = x - ix;
            float fy = y - iy;
            float u = fx * fx * (3f - 2f * fx);
            float v = fy * fy * (3f - 2f * fy);
            float a = Hash2D(ix, iy);
            float b = Hash2D(ix + 1, iy);
            float c = Hash2D(ix, iy + 1);
            float d = Hash2D(ix + 1, iy + 1);
            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }
    }
}
