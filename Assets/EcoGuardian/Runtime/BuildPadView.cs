using System;
using UnityEngine;
using EcoGuardian.Core;

namespace EcoGuardian
{
    /// <summary>
    /// Renders organic circular carved stone rune pedestals for tower build slots,
    /// replacing flat UI rectangles with painted-forest stone pads and interactive glow feedback.
    /// </summary>
    public sealed class BuildPadView
    {
        Texture2D normalRuneTex;
        Texture2D trapRuneTex;
        Texture2D padGlowTex;
        bool ready;

        public void EnsureTextures()
        {
            if (ready) return;
            ready = true;
            normalRuneTex = BuildRunePedestal(128, false);
            trapRuneTex = BuildRunePedestal(128, true);
            padGlowTex = BuildGlowRing(128);
        }

        public void DrawPads(
            Simulation game,
            int choosing,
            int hoveredPad,
            float time,
            Texture2D propsSheet,
            GuardianVfx vfx,
            Func<V, Vector2> toScreen)
        {
            EnsureTextures();
            int firstNormalPad = game.Level.pads.FindIndex(x => !x.trap && !x.polluted);

            for (int pi = 0; pi < game.Level.pads.Count; pi++)
            {
                var p = game.Level.pads[pi];
                var v = toScreen(p.position);

                if (p.polluted)
                {
                    vfx.DrawContactShadow(v + new Vector2(0, 9f), 58f, 24f, 0.56f);
                    GUI.color = new Color(0.58f, 0.25f, 0.72f, 0.20f + 0.08f * Mathf.Sin(time * 2.5f + pi));
                    GUI.DrawTexture(new Rect(v.x - 36f, v.y - 30f, 72f, 60f), vfx.SoftCircle);
                    GUI.color = Color.white;
                    if (propsSheet != null)
                        GUI.DrawTextureWithTexCoords(new Rect(v.x - 29f, v.y - 28f, 58f, 58f), propsSheet, new Rect(0.75f, 0f, 0.25f, 0.5f));
                    else
                        vfx.DrawRoundedBox(new Rect(v.x - 23f, v.y - 23f, 46f, 46f), new Color(0.28f, 0.14f, 0.32f), new Color(0.68f, 0.42f, 0.72f), 2f);
                    continue;
                }

                bool hasTower = game.Towers.Exists(t => t.pad == pi);
                bool isChoosing = choosing >= 0;
                bool isBombChoice = choosing == 3;
                bool isEligible = isChoosing && !hasTower && p.trap == isBombChoice && !game.IsBurning(p.position);
                bool isAffordable = isEligible && game.Energy >= Rules.Build[choosing];
                bool isHovered = pi == hoveredPad;

                // Soft dark oval drop shadow anchoring stone pedestal to terrain
                vfx.DrawContactShadow(v + new Vector2(0, 7f), 62f, 34f, 0.50f);

                // Selection / hover glow aura when placing a tower
                if (isEligible)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(time * 5.2f + pi * 0.7f);
                    Color glowCol = isAffordable
                        ? (p.trap ? new Color(1.00f, 0.78f, 0.30f) : new Color(0.42f, 0.96f, 0.64f))
                        : new Color(0.95f, 0.42f, 0.36f);
                    float glowAlpha = isHovered ? 0.85f : (0.28f + pulse * 0.28f);
                    float gSize = isHovered ? 78f : (66f + pulse * 5f);
                    GUI.color = new Color(glowCol.r, glowCol.g, glowCol.b, glowAlpha);
                    GUI.DrawTexture(new Rect(v.x - gSize * 0.5f, v.y - gSize * 0.5f + 1f, gSize, gSize), padGlowTex);
                    GUI.color = Color.white;
                }
                else if (isHovered && hasTower)
                {
                    Color hCol = p.trap ? new Color(0.98f, 0.78f, 0.38f, 0.45f) : new Color(0.54f, 0.90f, 0.68f, 0.45f);
                    GUI.color = hCol;
                    GUI.DrawTexture(new Rect(v.x - 36f, v.y - 36f, 72f, 72f), padGlowTex);
                    GUI.color = Color.white;
                }

                // Carved stone rune pedestal
                float scale = (isEligible && isHovered) ? 1.08f : 1.0f;
                float drawW = 58f * scale;
                float drawH = 54f * scale;
                Color tint;
                if (isChoosing && !isEligible && !hasTower)
                    tint = new Color(0.62f, 0.62f, 0.64f, 0.78f);
                else if (isEligible && isHovered)
                    tint = new Color(1.15f, 1.15f, 1.10f, 1f);
                else
                    tint = Color.white;

                GUI.color = tint;
                GUI.DrawTexture(new Rect(v.x - drawW * 0.5f, v.y - drawH * 0.5f + 2f, drawW, drawH), p.trap ? trapRuneTex : normalRuneTex);
                GUI.color = Color.white;

                // Tutorial step 1 guide pulse
                if (game.Tutorial == 0 && pi == firstNormalPad && !hasTower)
                {
                    float tp = 0.5f + 0.5f * Mathf.Sin(time * 6f);
                    vfx.DrawCrispRing(v, 31f + tp * 5f, new Color(0.54f, 0.92f, 0.68f, 0.55f + tp * 0.40f));
                }
            }
        }

        public void Dispose()
        {
            if (normalRuneTex != null) { UnityEngine.Object.Destroy(normalRuneTex); normalRuneTex = null; }
            if (trapRuneTex != null) { UnityEngine.Object.Destroy(trapRuneTex); trapRuneTex = null; }
            if (padGlowTex != null) { UnityEngine.Object.Destroy(padGlowTex); padGlowTex = null; }
        }

        static Texture2D BuildRunePedestal(int size, bool isTrap)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var px = new Color32[size * size];
            float half = size * 0.5f;

            Color stoneOuter = isTrap ? new Color(0.24f, 0.20f, 0.14f) : new Color(0.18f, 0.23f, 0.20f);
            Color stoneMid = isTrap ? new Color(0.42f, 0.35f, 0.25f) : new Color(0.36f, 0.40f, 0.36f);
            Color stoneHighlight = isTrap ? new Color(0.58f, 0.49f, 0.34f) : new Color(0.50f, 0.55f, 0.48f);
            Color runeColor = isTrap ? new Color(1.00f, 0.78f, 0.28f) : new Color(0.46f, 0.96f, 0.68f);
            Color mossColor = new Color(0.22f, 0.38f, 0.22f);

            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f - half) / half;
                    float ang = Mathf.Atan2(ny, nx);
                    // Slightly flattened 3/4 oval perspective for painted top-down depth
                    float ex = nx;
                    float ey = ny * 1.12f;
                    float r = Mathf.Sqrt(ex * ex + ey * ey);

                    // Organic hand-carved rim wobble
                    float rimWobble = Mathf.Sin(ang * 7f) * 0.022f + Mathf.Cos(ang * 11f + 1.2f) * 0.015f;
                    float outerR = 0.89f + rimWobble;
                    if (r > outerR + 0.03f) continue;

                    float alpha = Mathf.Clamp01((outerR - r) / 0.045f);
                    float light = Mathf.Clamp01(0.55f - ny * 0.42f - nx * 0.18f);
                    float grain = Hash(x, y) * 0.07f;

                    Color col;
                    // Radial carved stone slab cracks (8 segments)
                    float segAng = Mathf.Abs(Mathf.Sin(ang * 4f));
                    bool crack = r > 0.46f && r < 0.84f && segAng < 0.055f;

                    if (r > 0.78f + rimWobble)
                    {
                        col = Color.Lerp(stoneOuter, stoneMid, light * 0.5f);
                        // Subtle moss tufts tucked into stone rim
                        if (Mathf.Sin(ang * 5f + 0.8f) > 0.55f && !isTrap)
                            col = Color.Lerp(col, mossColor, 0.55f);
                    }
                    else if (r > 0.50f)
                    {
                        col = Color.Lerp(stoneMid, stoneHighlight, light * 0.65f) + new Color(grain, grain, grain, 0f);
                        if (crack) col = Color.Lerp(col, stoneOuter * 0.7f, 0.7f);
                    }
                    else
                    {
                        // Recessed inner carved slate circle
                        float bowl = Mathf.Clamp01(r / 0.50f);
                        col = Color.Lerp(stoneOuter * 0.82f, stoneMid * 0.85f, bowl * 0.6f + light * 0.3f);
                    }

                    // Glowing carved rune circle
                    float runeRingDist = Mathf.Abs(r - 0.61f);
                    float ringMask = Mathf.Clamp01(1f - runeRingDist / 0.042f);
                    // Subtle inner glowing sigil
                    float sigilMask = 0f;
                    if (isTrap)
                    {
                        // Amber 4-point blast/star rune
                        float radialStar = Mathf.Abs(Mathf.Cos(ang * 2f));
                        float starDist = Mathf.Abs(r - (0.16f + radialStar * 0.18f));
                        sigilMask = r < 0.40f ? Mathf.Clamp01(1f - starDist / 0.042f) * 0.9f : 0f;
                    }
                    else
                    {
                        // Emerald diamond/leaf guardian rune
                        float diamond = Mathf.Abs(ex) + Mathf.Abs(ey);
                        float dEdge = Mathf.Abs(diamond - 0.30f);
                        sigilMask = Mathf.Clamp01(1f - dEdge / 0.045f) * 0.85f;
                        if (r < 0.11f) sigilMask = Mathf.Max(sigilMask, 0.75f * (1f - r / 0.11f));
                    }
                    // Carved tick marks around rune ring
                    if (r > 0.53f && r < 0.70f && Mathf.Abs(Mathf.Sin(ang * 4f + Mathf.PI * 0.25f)) < 0.065f)
                        sigilMask = Mathf.Max(sigilMask, 0.72f);

                    float glow = Mathf.Max(ringMask * 0.85f, sigilMask);
                    if (glow > 0.01f)
                    {
                        float innerSoft = Mathf.Clamp01(1f - runeRingDist / 0.11f) * 0.28f;
                        col = Color.Lerp(col, runeColor, Mathf.Clamp01(glow * 0.92f + innerSoft));
                    }

                    // Bottom bevel rim for 3D pedestal weight
                    if (ny > 0.2f && r > 0.72f)
                        col *= Mathf.Lerp(1f, 0.65f, Mathf.Clamp01((ny - 0.2f) / 0.65f));

                    px[y * size + x] = new Color32(
                        (byte)Mathf.Clamp(col.r * 255f, 0, 255),
                        (byte)Mathf.Clamp(col.g * 255f, 0, 255),
                        (byte)Mathf.Clamp(col.b * 255f, 0, 255),
                        (byte)Mathf.Clamp(alpha * 255f, 0, 255)
                    );
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        static Texture2D BuildGlowRing(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var px = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                float dy = (y + 0.5f - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ring = Mathf.Exp(-Mathf.Pow((r - 0.74f) / 0.14f, 2f));
                    float fill = r < 0.74f ? 0.22f * (1f - r / 0.74f) : 0f;
                    float a = Mathf.Clamp01(ring * 0.92f + fill);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        static float Hash(int x, int y)
        {
            unchecked
            {
                int n = x * 1973 + y * 9277 + 26699;
                n = (n << 13) ^ n;
                return ((n * (n * n * 15731 + 789221) + 1376312589) & 0x7fffffff) / (float)0x7fffffff;
            }
        }
    }
}
