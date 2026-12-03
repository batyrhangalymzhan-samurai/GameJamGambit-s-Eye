// Living lava and living resin inside the dice. Plain HLSL without any URP include.
// The same maths as Scripts/living.py: solid noise in object space, the time walks slowly on a big circle through the noise.
#ifndef LIVING_DICE_INCLUDED
#define LIVING_DICE_INCLUDED

uint3 LD_Hash(uint3 v)
{
    v = v * 1664525u + 1013904223u;
    v.x += v.y * v.z; v.y += v.z * v.x; v.z += v.x * v.y;
    v ^= v >> 16u;
    v.x += v.y * v.z; v.y += v.z * v.x; v.z += v.x * v.y;
    return v;
}

float3 LD_Rand(int3 cell)
{
    uint3 h = LD_Hash(uint3(cell + int3(32768, 32768, 32768)));
    return float3(h & uint3(65535u, 65535u, 65535u)) / 65535.0;
}

float LD_Corner(int3 cell, float3 f, int3 o)
{
    return dot(normalize(LD_Rand(cell + o) * 2.0 - 1.0 + 1e-5), f - float3(o));
}

// gradient noise, about 0..1 with the middle at 0.5
float LD_Noise(float3 p)
{
    float3 c = floor(p);
    float3 f = p - c;
    float3 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
    int3 i = int3(c);
    float x00 = lerp(LD_Corner(i, f, int3(0, 0, 0)), LD_Corner(i, f, int3(1, 0, 0)), u.x);
    float x10 = lerp(LD_Corner(i, f, int3(0, 1, 0)), LD_Corner(i, f, int3(1, 1, 0)), u.x);
    float x01 = lerp(LD_Corner(i, f, int3(0, 0, 1)), LD_Corner(i, f, int3(1, 0, 1)), u.x);
    float x11 = lerp(LD_Corner(i, f, int3(0, 1, 1)), LD_Corner(i, f, int3(1, 1, 1)), u.x);
    return 0.5 + 0.50 * lerp(lerp(x00, x10, u.y), lerp(x01, x11, u.y), u.z);
}

float LD_Fbm(float3 p)
{
    return (LD_Noise(p) + 0.5 * LD_Noise(p * 2.0 + 11.3)) / 1.5;
}

float3 LD_Warp(float3 p, float amount)
{
    return (float3(LD_Noise(p), LD_Noise(p + float3(17.1, 5.3, 9.7)), LD_Noise(p + float3(3.9, 41.7, 23.2))) - 0.5) * amount;
}

// x: distance to the nearest crack, y: a random number of the plate
float2 LD_Plates(float3 p)
{
    float3 c = floor(p);
    float3 f = p - c;
    int3 n = int3(c);
    int3 best = int3(0, 0, 0);
    float3 mr = float3(0.0, 0.0, 0.0);
    float md = 8.0;
    int i, j, k;
    for (k = -1; k <= 1; k++)
    for (j = -1; j <= 1; j++)
    for (i = -1; i <= 1; i++)
    {
        int3 g = int3(i, j, k);
        float3 r = float3(g) + LD_Rand(n + g) - f;
        float d = dot(r, r);
        if (d < md) { md = d; mr = r; best = g; }
    }
    float e = 8.0;
    for (k = -1; k <= 1; k++)
    for (j = -1; j <= 1; j++)
    for (i = -1; i <= 1; i++)
    {
        int3 g = best + int3(i, j, k);
        float3 r = float3(g) + LD_Rand(n + g) - f;
        float3 d = r - mr;
        if (dot(d, d) > 1e-5)
            e = min(e, dot(0.5 * (mr + r), normalize(d)));
    }
    return float2(e, LD_Rand(n + best + int3(101, 57, 33)).x);
}

// stars that twinkle inside the body: brightness 0..1
float LD_Stars(float3 p, float time)
{
    p *= 3.6;
    float3 c = floor(p);
    float3 f = p - c;
    int3 n = int3(c);
    float s = 0.0;
    int i, j, k;
    for (k = -1; k <= 1; k++)
    for (j = -1; j <= 1; j++)
    for (i = -1; i <= 1; i++)
    {
        int3 g = int3(i, j, k);
        float3 q = LD_Rand(n + g);
        float3 w = LD_Rand(n + g + int3(71, 19, 47));
        float big = lerp(0.10, 0.26, smoothstep(0.45, 0.95, w.y)) * (0.55 + 0.45 * sin(time * 1.96 + w.x * 6.2832));
        s = max(s, (1.0 - smoothstep(big * 0.55, big, length(float3(g) + q - f))) * smoothstep(0.45, 0.50, w.y));
    }
    return s;
}

// closed walk through the noise at a calm, even speed (noise units per second)
float3 LD_Circle(float time, float speed, float turn, float phase)
{
    float seconds = 60.0;
    float r = speed * seconds / 6.2832;
    float a = turn * 6.2832 * frac(time / seconds) + phase;
    return float3(cos(a), sin(a), 0.4 * sin(a)) * r;
}

// color: lit by the scene, glow: light of its own, melt: how much the glow replaces the surface, height: relief of the crust
void LD_Lava(float3 p, float time, float speed, float size, float width,
             float3 c0, float3 c1, float3 m0, float3 m1, float3 m2, float3 m3,
             out float3 color, out float3 glow, out float melt, out float height)
{
    float3 a = LD_Circle(time, speed, 1.0, 0.0);
    float3 b = LD_Circle(time, speed * 1.2, -1.0, 1.3);
    float3 q = p + LD_Warp((p + a) * size, 0.75 / size) + LD_Warp((p + b) * 2.6 * size, 0.20 / size);
    float2 v = LD_Plates(q * 1.45 * size);
    float e = v.x;
    float pool = smoothstep(0.46, 0.68, LD_Fbm((p + b) * 0.85 * size));
    float w = (0.055 + 0.17 * pool) * width;
    melt = 1.0 - smoothstep(w * 0.55, w, e);
    float core = 1.0 - smoothstep(0.0, w * 0.60, e);
    float pulse = lerp(0.62, 0.95, smoothstep(0.30, 0.70, LD_Fbm((p + a * 1.8) * 1.5 * size)));
    float halo = (1.0 - smoothstep(0.0, w + 0.16, e)) * pulse;
    float heat = (0.36 + 0.56 * core) * pulse;
    float grit = LD_Fbm(q * 5.0 * size);
    color = lerp(c0, c1, 0.7 * v.y + 0.3 * smoothstep(0.35, 0.65, grit));
    color = lerp(color, m0, 0.85 * halo);
    glow = lerp(m0, m1, saturate((heat - 0.18) / 0.24));
    glow = lerp(glow, m2, saturate((heat - 0.42) / 0.28));
    glow = lerp(glow, m3, saturate((heat - 0.70) / 0.26));
    height = smoothstep(w * 0.5, w + 0.16, e) + 0.30 * grit;
}

// calm warm crust for arms and legs
void LD_Crust(float3 p, float size, float3 c0, float3 c1, out float3 color, out float height)
{
    float grit = LD_Fbm(p * 2.2 * size);
    color = lerp(c0, c1, smoothstep(0.30, 0.70, grit));
    height = 0.35 * grit;
}

// eye: object space direction from the surface to the camera
void LD_Liquid(float3 p, float3 eye, float time, float speed, float size, float currents, float stars,
               float3 c0, float3 c1, float3 c2, float3 c3, float3 star, out float3 color, out float3 glow)
{
    float3 a = LD_Circle(time, speed, 1.0, 0.0);
    float3 b = LD_Circle(time, speed, -1.0, 2.1);
    float3 w1 = LD_Warp((p + a) * 0.95 * size, 1.9 / size);
    float3 w2 = LD_Warp((p + w1 + b) * 1.1 * size, 1.3 / size);
    float n = LD_Fbm((p + w1 * 0.45 + w2) * 0.95 * size);
    float f = smoothstep(0.26, 0.74, n);
    color = lerp(c0, c1, smoothstep(0.04, 0.347, f));
    color = lerp(color, c2, smoothstep(0.347, 0.653, f));
    color = lerp(color, c3, smoothstep(0.653, 0.96, f));
    float d = abs(n - 0.57);
    glow = c3 * currents * (0.45 * (1.0 - smoothstep(0.0, 0.035, d)) + 1.0 - smoothstep(0.0, 0.011, d));
    if (stars > 0.0)
        glow += star * stars * LD_Stars(p - eye * 0.35 + a * 0.22, time);
}
#endif
