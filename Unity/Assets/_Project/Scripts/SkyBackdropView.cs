using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Horse.Gameplay
{
    /// <summary>
    /// Renders a switchable BackgroundTheme (e.g. "Пэрриш"):
    /// - Camera-aligned procedural sky-gradient quad (deep cobalt zenith -> warm golden horizon)
    /// - Procedural sculpted painterly cumulus cloud clusters (smooth inflated normals, no AI images)
    /// - Global shader environment vectors & scene lighting synced live without restart
    /// </summary>
    internal sealed class SkyBackdropView : IDisposable
    {
        struct CloudSlot
        {
            public Transform transform;
            public Vector3 baseLocalPos;
            public float driftSpeed;
            public float bobPhase;
            public float bobAmp;
            public float wrapHalfX;
            public bool isLower;
        }

        static readonly int ZenithColorProp = Shader.PropertyToID("_ZenithColor");
        static readonly int MidSkyColorProp = Shader.PropertyToID("_MidSkyColor");
        static readonly int HorizonGlowColorProp = Shader.PropertyToID("_HorizonGlowColor");
        static readonly int SunCoreColorProp = Shader.PropertyToID("_SunCoreColor");
        static readonly int AbyssSkyColorProp = Shader.PropertyToID("_AbyssSkyColor");
        static readonly int MimicTintColorProp = Shader.PropertyToID("_MimicTintColor");
        static readonly int SkyCloudLitProp = Shader.PropertyToID("_CloudLitColor");
        static readonly int SkyCloudShadowProp = Shader.PropertyToID("_CloudShadowColor");
        static readonly int HorizonHeightProp = Shader.PropertyToID("_HorizonHeight");
        static readonly int HorizonBandWidthProp = Shader.PropertyToID("_HorizonBandWidth");
        static readonly int SunPosProp = Shader.PropertyToID("_SunPos");
        static readonly int DriftParamsProp = Shader.PropertyToID("_DriftParams");
        static readonly int MimicBlendProp = Shader.PropertyToID("_MimicBlend");

        static readonly int CloudLitProp = Shader.PropertyToID("_LitColor");
        static readonly int CloudMidProp = Shader.PropertyToID("_MidColor");
        static readonly int CloudShadowProp = Shader.PropertyToID("_ShadowColor");
        static readonly int CloudRimProp = Shader.PropertyToID("_RimColor");
        static readonly int CloudOpacityProp = Shader.PropertyToID("_Opacity");
        static readonly int CloudSunDirProp = Shader.PropertyToID("_SunDir");
        static readonly int CloudMimicTintProp = Shader.PropertyToID("_MimicTint");

        static readonly int EnvZenithGlobal = Shader.PropertyToID("_HorseEnvZenith");
        static readonly int EnvHorizonGlobal = Shader.PropertyToID("_HorseEnvHorizon");
        static readonly int EnvNadirGlobal = Shader.PropertyToID("_HorseEnvNadir");

        const float BackdropDepth = 54f;

        readonly Transform skyQuadTransform;
        readonly MeshRenderer skyQuadRenderer;
        readonly Transform cloudRoot;
        readonly Mesh quadMesh;
        readonly List<Object> owned = new List<Object>();
        readonly List<CloudSlot> clouds = new List<CloudSlot>();

        Material skyMat;
        Material cloudMat;
        BackgroundTheme currentBg;
        int builtClusterCount = -1;
        int builtSeed = -1;
        float clock;
        bool visible;

        public SkyBackdropView(Transform root, Camera cam)
        {
            quadMesh = BuildQuadMesh();

            var skyGo = new GameObject("SkyBackdropQuad");
            skyQuadTransform = skyGo.transform;
            skyQuadTransform.SetParent(cam.transform, false);
            skyQuadTransform.localPosition = new Vector3(0f, 0f, BackdropDepth);
            skyQuadTransform.localRotation = Quaternion.identity;
            skyGo.AddComponent<MeshFilter>().sharedMesh = quadMesh;
            skyQuadRenderer = skyGo.AddComponent<MeshRenderer>();
            ConfigureRenderer(skyQuadRenderer);

            var cloudGo = new GameObject("PainterlyClouds");
            cloudRoot = cloudGo.transform;
            cloudRoot.SetParent(root, false);

            SetVisible(false);
        }

        public BackgroundTheme CurrentBackground => currentBg;

        public void SetVisible(bool show)
        {
            visible = show;
            if (skyQuadTransform) skyQuadTransform.gameObject.SetActive(show);
            if (cloudRoot) cloudRoot.gameObject.SetActive(show);
            if (!show)
            {
                Shader.SetGlobalVector(EnvZenithGlobal, Vector4.zero);
                Shader.SetGlobalVector(EnvHorizonGlobal, Vector4.zero);
                Shader.SetGlobalVector(EnvNadirGlobal, Vector4.zero);
            }
        }

        public void ApplyBackground(BackgroundTheme bg, Light keyLight, bool fastMode)
        {
            currentBg = bg;
            if (!bg)
            {
                SetVisible(false);
                return;
            }

            Shader skyShader = bg.skyShader ? bg.skyShader : Shader.Find("Horse/Parrish Sky");
            Shader cloudShader = bg.cloudShader ? bg.cloudShader : Shader.Find("Horse/Painterly Cloud");

            if (skyShader && (!skyMat || skyMat.shader != skyShader))
            {
                skyMat = new Material(skyShader) { name = "RuntimeParrishSky" };
                owned.Add(skyMat);
                skyQuadRenderer.sharedMaterial = skyMat;
            }
            if (cloudShader && (!cloudMat || cloudMat.shader != cloudShader))
            {
                cloudMat = new Material(cloudShader) { name = "RuntimePainterlyCloud", enableInstancing = true };
                owned.Add(cloudMat);
                for (int i = 0; i < clouds.Count; i++)
                {
                    var mr = clouds[i].transform ? clouds[i].transform.GetComponent<MeshRenderer>() : null;
                    if (mr) mr.sharedMaterial = cloudMat;
                }
            }

            if (skyMat)
            {
                skyMat.SetColor(ZenithColorProp, bg.zenithColor);
                skyMat.SetColor(MidSkyColorProp, bg.midSkyColor);
                skyMat.SetColor(HorizonGlowColorProp, bg.horizonGlowColor);
                skyMat.SetColor(SunCoreColorProp, bg.sunCoreColor);
                skyMat.SetColor(AbyssSkyColorProp, bg.abyssSkyColor);
                skyMat.SetColor(MimicTintColorProp, bg.mimicTintColor);
                skyMat.SetColor(SkyCloudLitProp, bg.cloudLitColor);
                skyMat.SetColor(SkyCloudShadowProp, bg.cloudShadowColor);
                skyMat.SetFloat(HorizonHeightProp, bg.horizonHeight);
                skyMat.SetFloat(HorizonBandWidthProp, bg.horizonBandWidth);
            }

            if (cloudMat)
            {
                cloudMat.SetColor(CloudLitProp, bg.cloudLitColor);
                cloudMat.SetColor(CloudMidProp, bg.cloudMidColor);
                cloudMat.SetColor(CloudShadowProp, bg.cloudShadowColor);
                cloudMat.SetColor(CloudRimProp, bg.cloudRimColor);
                cloudMat.SetFloat(CloudOpacityProp, bg.cloudOpacity);
                cloudMat.SetColor(CloudMimicTintProp, bg.mimicTintColor);
                Vector3 sunDir = (Quaternion.Euler(bg.keyLightAngles) * Vector3.back).normalized;
                // Keep sunlit illumination angling warmly from upper horizon ahead of the camera
                sunDir = (sunDir + new Vector3(0.20f, 0.35f, 0.65f)).normalized;
                cloudMat.SetVector(CloudSunDirProp, new Vector4(sunDir.x, sunDir.y, sunDir.z, 0f));
            }

            if (builtClusterCount != bg.cloudClusterCount || builtSeed != bg.cloudSeed)
                RebuildClouds(bg);

            // Sync scene lighting & global Parrish environment reflections for jelly/honey tiles & bone+gold knight
            if (keyLight)
            {
                keyLight.color = bg.keyLightColor;
                keyLight.intensity = fastMode ? bg.keyLightIntensity * 1.12f : bg.keyLightIntensity;
                keyLight.transform.rotation = Quaternion.Euler(bg.keyLightAngles);
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = bg.ambientSkyColor;
            RenderSettings.ambientEquatorColor = bg.ambientEquatorColor;
            RenderSettings.ambientGroundColor = bg.ambientGroundColor;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = bg.fogStartDistance;
            RenderSettings.fogEndDistance = bg.fogEndDistance;
            RenderSettings.fogColor = bg.horizonFogColor;

            Shader.SetGlobalVector(EnvZenithGlobal, new Vector4(bg.envZenithColor.r, bg.envZenithColor.g, bg.envZenithColor.b, 1f));
            Shader.SetGlobalVector(EnvHorizonGlobal, new Vector4(bg.envHorizonColor.r, bg.envHorizonColor.g, bg.envHorizonColor.b, 1f));
            Shader.SetGlobalVector(EnvNadirGlobal, new Vector4(bg.envNadirColor.r, bg.envNadirColor.g, bg.envNadirColor.b, 1f));

            SetVisible(true);
        }

        public void Tick(Camera cam, float dt, float scroll, float mimicBlend)
        {
            if (!visible || !currentBg || !cam) return;
            clock += dt;

            // Fit sky backdrop quad strictly to camera frustum at BackdropDepth
            float frustumH = 2f * BackdropDepth * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float frustumW = frustumH * Mathf.Max(0.25f, cam.aspect);
            skyQuadTransform.localPosition = new Vector3(0f, 0f, BackdropDepth);
            skyQuadTransform.localScale = new Vector3(frustumW * 1.16f, frustumH * 1.16f, 1f);

            if (skyMat)
            {
                float yawNorm = Mathf.DeltaAngle(0f, cam.transform.eulerAngles.y) / 90f;
                skyMat.SetVector(SunPosProp, new Vector4(
                    currentBg.sunPosition.x - yawNorm * 0.14f,
                    currentBg.sunPosition.y,
                    currentBg.sunRadius,
                    Mathf.Max(0.35f, cam.aspect)));
                skyMat.SetVector(DriftParamsProp, new Vector4(
                    clock * currentBg.cloudDriftSpeed,
                    scroll * 0.12f,
                    yawNorm,
                    currentBg.painterlyGrain));
                skyMat.SetFloat(MimicBlendProp, mimicBlend);
            }

            if (cloudMat)
                cloudMat.SetFloat(MimicBlendProp, mimicBlend);

            // Drift clouds gently horizontally & gently scroll lower clouds beneath the floating board
            float speed = currentBg.cloudDriftSpeed;
            for (int i = 0; i < clouds.Count; i++)
            {
                CloudSlot c = clouds[i];
                if (!c.transform) continue;
                Vector3 p = c.baseLocalPos;
                float span = c.wrapHalfX * 2f;
                float x = p.x + clock * c.driftSpeed * speed;
                x = Mathf.Repeat(x + c.wrapHalfX, span) - c.wrapHalfX;
                float y = p.y + Mathf.Sin(clock * 0.55f + c.bobPhase) * c.bobAmp;
                float z = p.z;
                if (c.isLower)
                {
                    // Gentle parallax drift backward beneath the hovering board as the knight advances
                    float zSpan = 26f;
                    z = Mathf.Repeat(p.z - scroll * 0.22f + 2f, zSpan) - 2f;
                }
                c.transform.localPosition = new Vector3(x, y, z);
            }
        }

        void RebuildClouds(BackgroundTheme bg)
        {
            for (int i = 0; i < clouds.Count; i++)
                if (clouds[i].transform) Object.Destroy(clouds[i].transform.gameObject);
            clouds.Clear();

            builtClusterCount = Mathf.Clamp(bg.cloudClusterCount, 4, 24);
            builtSeed = bg.cloudSeed;
            var rng = new System.Random(builtSeed);

            // 3 distinct sculpted painterly cumulus cluster prototypes (shared meshes -> GPU instanced!)
            var prototypes = new Mesh[3];
            for (int p = 0; p < prototypes.Length; p++)
            {
                prototypes[p] = BuildPainterlyCloudClusterMesh(builtSeed + p * 97, p);
                owned.Add(prototypes[p]);
            }

            // Layer A: Sculpted painterly Maxfield Parrish cumulus banks framing left & right sky flanks cleanly
            int flankCount = Mathf.Max(6, builtClusterCount - 2);
            for (int i = 0; i < flankCount; i++)
            {
                bool rightSide = (i & 1) == 1;
                float side = rightSide ? 1f : -1f;
                float t = flankCount > 1 ? i / (float)(flankCount - 1) : 0.5f;
                float z = Mathf.Lerp(4.5f, 23.0f, t) + Range(rng, -0.7f, 0.7f);
                float x = side * (7.0f + t * 2.4f + Range(rng, 0.2f, 1.8f));
                float y = Mathf.Lerp(-3.2f, -0.5f, t) + Range(rng, -0.4f, 0.4f);
                float scale = Mathf.Lerp(1.05f, 1.90f, t) * Range(rng, 0.88f, 1.12f);

                SpawnCloud(prototypes[i % prototypes.Length], $"CloudBank_{i}",
                    new Vector3(x, y, z),
                    new Vector3(scale * 1.65f, scale * 0.65f, scale * 1.05f),
                    Range(rng, -12f, 12f),
                    driftSpeed: Range(rng, 0.08f, 0.16f) * (rightSide ? -1f : 1f),
                    bobPhase: Range(rng, 0f, 6.28f),
                    bobAmp: Range(rng, 0.05f, 0.12f),
                    wrapHalfX: 16f,
                    isLower: false);
            }

            // Layer B: Two distant horizon cumulus banks glowing far BEYOND the floating ribbon tip (z = 24..31)
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                float x = side * Range(rng, 3.6f, 6.4f);
                float z = 25.0f + i * 3.5f;
                float y = -0.8f + i * 0.7f;
                float scale = 2.4f + i * 0.35f;

                SpawnCloud(prototypes[(i + 2) % prototypes.Length], $"CloudHorizon_{i}",
                    new Vector3(x, y, z),
                    new Vector3(scale * 1.85f, scale * 0.72f, scale * 0.90f),
                    Range(rng, -10f, 10f),
                    driftSpeed: side * 0.07f,
                    bobPhase: Range(rng, 0f, 6.28f),
                    bobAmp: 0.07f,
                    wrapHalfX: 18f,
                    isLower: false);
            }
        }

        void SpawnCloud(Mesh mesh, string name, Vector3 pos, Vector3 scale, float yawDeg,
            float driftSpeed, float bobPhase, float bobAmp, float wrapHalfX, bool isLower)
        {
            var go = new GameObject(name);
            var t = go.transform;
            t.SetParent(cloudRoot, false);
            t.localPosition = pos;
            t.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
            t.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            ConfigureRenderer(mr);
            if (cloudMat) mr.sharedMaterial = cloudMat;

            clouds.Add(new CloudSlot
            {
                transform = t,
                baseLocalPos = pos,
                driftSpeed = driftSpeed,
                bobPhase = bobPhase,
                bobAmp = bobAmp,
                wrapHalfX = wrapHalfX,
                isLower = isLower
            });
        }

        /// <summary>
        /// Builds one sculptural billowing cumulus cloud from 6 overlapping soft spheres
        /// with blended outward cluster normals (classic stylized painterly cloud shading trick).
        /// </summary>
        static Mesh BuildPainterlyCloudClusterMesh(int seed, int variant)
        {
            var rng = new System.Random(seed);
            // Curated plush billowing Maxfield Parrish cumulus domes (tightly merged, wide painterly silhouette)
            Vector4[] puffs = variant switch
            {
                0 => new[]
                {
                    new Vector4( 0.00f,  0.16f,  0.00f, 1.05f),
                    new Vector4(-0.62f,  0.04f,  0.05f, 0.84f),
                    new Vector4( 0.66f,  0.06f, -0.05f, 0.86f),
                    new Vector4(-0.24f,  0.34f, -0.06f, 0.78f),
                    new Vector4( 0.30f,  0.30f,  0.08f, 0.74f),
                    new Vector4(-1.05f, -0.06f,  0.02f, 0.62f),
                    new Vector4( 1.08f, -0.05f,  0.04f, 0.64f)
                },
                1 => new[]
                {
                    new Vector4( 0.08f,  0.22f,  0.00f, 1.08f),
                    new Vector4(-0.56f,  0.08f,  0.08f, 0.86f),
                    new Vector4( 0.74f,  0.02f, -0.06f, 0.80f),
                    new Vector4(-0.14f, -0.02f,  0.14f, 0.82f),
                    new Vector4( 0.42f,  0.34f,  0.06f, 0.70f),
                    new Vector4(-0.98f, -0.05f, -0.03f, 0.64f)
                },
                _ => new[]
                {
                    new Vector4(-0.06f,  0.18f,  0.00f, 1.02f),
                    new Vector4( 0.58f,  0.12f,  0.05f, 0.88f),
                    new Vector4(-0.68f,  0.02f, -0.06f, 0.80f),
                    new Vector4( 0.18f,  0.38f, -0.04f, 0.74f),
                    new Vector4( 1.02f, -0.04f,  0.03f, 0.62f),
                    new Vector4(-0.30f, -0.04f,  0.12f, 0.76f)
                }
            };

            const int latSegs = 12;
            const int lonSegs = 18;
            var verts = new List<Vector3>(puffs.Length * (latSegs + 1) * (lonSegs + 1));
            var rawNormals = new List<Vector3>(verts.Capacity);
            var uvs = new List<Vector2>(verts.Capacity);
            var tris = new List<int>(puffs.Length * latSegs * lonSegs * 6);

            Vector3 boundsMin = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 boundsMax = new Vector3(float.MinValue, float.MinValue, float.MinValue);

            for (int p = 0; p < puffs.Length; p++)
            {
                Vector3 center = new Vector3(puffs[p].x, puffs[p].y, puffs[p].z);
                float rx = puffs[p].w * Range(rng, 0.96f, 1.06f);
                float ry = puffs[p].w * Range(rng, 0.74f, 0.88f); // Soft flattened cumulus belly
                float rz = puffs[p].w * Range(rng, 0.88f, 1.02f);

                int baseIdx = verts.Count;
                for (int lat = 0; lat <= latSegs; lat++)
                {
                    float v = lat / (float)latSegs;
                    float theta = v * Mathf.PI;
                    float sinT = Mathf.Sin(theta);
                    float cosT = Mathf.Cos(theta);

                    for (int lon = 0; lon <= lonSegs; lon++)
                    {
                        float u = lon / (float)lonSegs;
                        float phi = u * Mathf.PI * 2f;
                        float sinP = Mathf.Sin(phi);
                        float cosP = Mathf.Cos(phi);

                        Vector3 dir = new Vector3(sinT * cosP, cosT, sinT * sinP);
                        // Flatten underside slightly like real flat-bottomed cumulus clouds!
                        float yScale = dir.y < 0f ? ry * 0.62f : ry;
                        Vector3 pos = center + new Vector3(dir.x * rx, dir.y * yScale, dir.z * rz);

                        verts.Add(pos);
                        rawNormals.Add(dir.normalized);
                        uvs.Add(Vector2.zero);
                        boundsMin = Vector3.Min(boundsMin, pos);
                        boundsMax = Vector3.Max(boundsMax, pos);
                    }
                }

                int stride = lonSegs + 1;
                for (int lat = 0; lat < latSegs; lat++)
                {
                    for (int lon = 0; lon < lonSegs; lon++)
                    {
                        int a = baseIdx + lat * stride + lon;
                        int b = a + stride;
                        tris.Add(a); tris.Add(a + 1); tris.Add(b);
                        tris.Add(b); tris.Add(a + 1); tris.Add(b + 1);
                    }
                }
            }

            // Inflated painterly cloud normals: blend local sphere normal with whole-cluster outward normal
            Vector3 clusterCenter = (boundsMin + boundsMax) * 0.5f;
            clusterCenter.y -= (boundsMax.y - boundsMin.y) * 0.18f;
            float heightSpan = Mathf.Max(0.1f, boundsMax.y - boundsMin.y);
            var smoothNormals = new Vector3[verts.Count];
            for (int i = 0; i < verts.Count; i++)
            {
                Vector3 fromCenter = (verts[i] - clusterCenter).normalized;
                smoothNormals[i] = Vector3.Slerp(rawNormals[i], fromCenter, 0.66f).normalized;
                float heightNorm = Mathf.Clamp01((verts[i].y - boundsMin.y) / heightSpan);
                uvs[i] = new Vector2(heightNorm, 1f);
            }

            var mesh = new Mesh { name = $"PainterlyCloud_{variant}" };
            mesh.SetVertices(verts);
            mesh.SetNormals(smoothNormals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static float Range(System.Random rng, float min, float max) =>
            min + (float)rng.NextDouble() * (max - min);

        static void ConfigureRenderer(MeshRenderer renderer)
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        Mesh BuildQuadMesh()
        {
            var m = new Mesh { name = "SkyBackdropQuadMesh" };
            m.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f)
            };
            m.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            m.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateBounds();
            owned.Add(m);
            return m;
        }

        public void Dispose()
        {
            if (skyQuadTransform) Object.Destroy(skyQuadTransform.gameObject);
            if (cloudRoot) Object.Destroy(cloudRoot.gameObject);
            foreach (var asset in owned)
                if (asset) Object.Destroy(asset);
            owned.Clear();
            clouds.Clear();
        }
    }
}
