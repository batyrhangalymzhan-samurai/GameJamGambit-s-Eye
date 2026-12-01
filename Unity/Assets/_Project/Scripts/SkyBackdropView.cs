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
    /// - Blender SM_Cloud_01..04 cumulus clouds framing flanks & horizon with gentle parallax (never overlapping track)
    /// - Blender SM_Island_01..03 floating rock islands in the distance for depth & parallax
    /// - Global shader environment vectors & seamless board-to-horizon dissolve uniforms
    /// </summary>
    internal sealed class SkyBackdropView : IDisposable
    {
        struct SkyPropSlot
        {
            public Transform transform;
            public MeshRenderer renderer;
            public Vector3 baseLocalPos;
            public float driftSpeedX;
            public float parallaxZ;
            public float zMin;
            public float zMax;
            public float bobPhase;
            public float bobAmp;
            public float wrapHalfX;
            public float meshHeight;
            public bool isCloud;
            public bool isHorizon;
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
        static readonly int CloudHorizonProp = Shader.PropertyToID("_HorizonColor");
        static readonly int CloudOpacityProp = Shader.PropertyToID("_Opacity");
        static readonly int CloudHeightProp = Shader.PropertyToID("_CloudHeight");
        static readonly int CloudSunDirProp = Shader.PropertyToID("_SunDir");
        static readonly int CloudMimicTintProp = Shader.PropertyToID("_MimicTint");
        static readonly int FadeAlphaProp = Shader.PropertyToID("_FadeAlpha");

        static readonly int IslandColorProp = Shader.PropertyToID("_Color");
        static readonly int IslandShadowProp = Shader.PropertyToID("_ShadowColor");
        static readonly int IslandRimProp = Shader.PropertyToID("_RimColor");
        static readonly int IslandRimStrengthProp = Shader.PropertyToID("_RimStrength");
        static readonly int IslandHazeProp = Shader.PropertyToID("_HazeStrength");

        static readonly int EnvZenithGlobal = Shader.PropertyToID("_HorseEnvZenith");
        static readonly int EnvHorizonGlobal = Shader.PropertyToID("_HorseEnvHorizon");
        static readonly int EnvNadirGlobal = Shader.PropertyToID("_HorseEnvNadir");
        static readonly int HorizonFadeGlobal = Shader.PropertyToID("_HorseHorizonFade");
        static readonly int HorizonFogColorGlobal = Shader.PropertyToID("_HorseHorizonFogColor");

        const float BackdropDepth = 64f;

        readonly Transform skyQuadTransform;
        readonly MeshRenderer skyQuadRenderer;
        readonly Transform propsRoot;
        readonly Mesh quadMesh;
        readonly List<Object> owned = new List<Object>();
        readonly List<SkyPropSlot> props = new List<SkyPropSlot>();
        readonly MaterialPropertyBlock propBlock = new MaterialPropertyBlock();

        Material skyMat;
        Material cloudMat;
        Material islandTopMat;
        Material islandRockMat;
        BackgroundTheme currentBg;
        int boardColumns = 5;
        int builtSignature = -1;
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

            var propsGo = new GameObject("DreamSkyProps");
            propsRoot = propsGo.transform;
            propsRoot.SetParent(root, false);

            SetVisible(false);
        }

        public BackgroundTheme CurrentBackground => currentBg;

        public void SetBoardWidth(int columns)
        {
            int clamped = Mathf.Clamp(columns, 3, 8);
            if (boardColumns == clamped) return;
            boardColumns = clamped;
            if (currentBg && visible)
                RebuildSkyProps(currentBg);
        }

        public void SetVisible(bool show)
        {
            visible = show;
            if (skyQuadTransform) skyQuadTransform.gameObject.SetActive(show);
            if (propsRoot) propsRoot.gameObject.SetActive(show);
            if (!show)
            {
                Shader.SetGlobalVector(EnvZenithGlobal, Vector4.zero);
                Shader.SetGlobalVector(EnvHorizonGlobal, Vector4.zero);
                Shader.SetGlobalVector(EnvNadirGlobal, Vector4.zero);
                Shader.SetGlobalVector(HorizonFadeGlobal, Vector4.zero);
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
            Shader islandShader = bg.islandShader ? bg.islandShader : Shader.Find("Horse/Dream Island");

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
            }
            if (islandShader && (!islandTopMat || islandTopMat.shader != islandShader))
            {
                islandTopMat = new Material(islandShader) { name = "RuntimeIslandTop", enableInstancing = true };
                islandRockMat = new Material(islandShader) { name = "RuntimeIslandRock", enableInstancing = true };
                owned.Add(islandTopMat);
                owned.Add(islandRockMat);
            }

            Vector3 sunDir = (Quaternion.Euler(bg.keyLightAngles) * Vector3.back).normalized;
            sunDir = (sunDir + new Vector3(0.18f, 0.36f, 0.62f)).normalized;
            Vector4 sunDirVec = new Vector4(sunDir.x, sunDir.y, sunDir.z, 0f);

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
                cloudMat.SetColor(CloudHorizonProp, bg.horizonFogColor);
                cloudMat.SetFloat(CloudOpacityProp, bg.cloudOpacity);
                cloudMat.SetColor(CloudMimicTintProp, bg.mimicTintColor);
                cloudMat.SetVector(CloudSunDirProp, sunDirVec);
            }

            if (islandTopMat && islandRockMat)
            {
                islandTopMat.SetColor(IslandColorProp, bg.islandTopColor);
                islandTopMat.SetColor(IslandShadowProp, Color.Lerp(bg.islandRockColor, bg.islandTopColor, 0.35f));
                islandTopMat.SetColor(IslandRimProp, bg.islandRimColor);
                islandTopMat.SetColor(CloudHorizonProp, bg.horizonFogColor);
                islandTopMat.SetFloat(IslandRimStrengthProp, 0.65f);
                islandTopMat.SetFloat(IslandHazeProp, 0.50f);
                islandTopMat.SetVector(CloudSunDirProp, sunDirVec);
                islandTopMat.SetColor(CloudMimicTintProp, bg.mimicTintColor);

                islandRockMat.SetColor(IslandColorProp, bg.islandRockColor);
                islandRockMat.SetColor(IslandShadowProp, bg.islandShadowColor);
                islandRockMat.SetColor(IslandRimProp, bg.islandRimColor);
                islandRockMat.SetColor(CloudHorizonProp, bg.horizonFogColor);
                islandRockMat.SetFloat(IslandRimStrengthProp, 0.50f);
                islandRockMat.SetFloat(IslandHazeProp, 0.56f);
                islandRockMat.SetVector(CloudSunDirProp, sunDirVec);
                islandRockMat.SetColor(CloudMimicTintProp, bg.mimicTintColor);
            }

            int sig = ComputeBuildSignature(bg);
            if (builtSignature != sig)
            {
                builtSignature = sig;
                RebuildSkyProps(bg);
            }

            if (keyLight)
            {
                keyLight.color = bg.keyLightColor;
                keyLight.intensity = fastMode ? bg.keyLightIntensity * 1.10f : bg.keyLightIntensity;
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
            Shader.SetGlobalVector(HorizonFadeGlobal, new Vector4(bg.horizonFadeStartRow, bg.horizonFadeEndRow, bg.horizonAlphaStartRow, 1f));
            Shader.SetGlobalVector(HorizonFogColorGlobal, new Vector4(bg.horizonFogColor.r, bg.horizonFogColor.g, bg.horizonFogColor.b, 1f));

            SetVisible(true);
        }

        public void SetMapMode(bool mapMode, float followZ = 0f, float offsetY = 0f)
        {
            if (propsRoot)
                propsRoot.localPosition = new Vector3(0f, offsetY, mapMode ? followZ : 0f);
            for (int i = 0; i < props.Count; i++)
            {
                if (!props[i].isCloud && props[i].transform)
                    props[i].transform.gameObject.SetActive(!mapMode);
            }
            if (currentBg && visible)
            {
                if (mapMode)
                    Shader.SetGlobalVector(HorizonFadeGlobal, new Vector4(16.0f, 34.0f, 24.0f, 1f));
                else
                    Shader.SetGlobalVector(HorizonFadeGlobal, new Vector4(currentBg.horizonFadeStartRow, currentBg.horizonFadeEndRow, currentBg.horizonAlphaStartRow, 1f));
            }
        }

        public void Tick(Camera cam, float dt, float scroll, float mimicBlend)
        {
            if (!visible || !currentBg || !cam) return;
            clock += dt;

            // Keep sky backdrop quad covering 100% of camera frustum at BackdropDepth
            float frustumH = 2f * BackdropDepth * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float frustumW = frustumH * Mathf.Max(0.25f, cam.aspect);
            skyQuadTransform.localPosition = new Vector3(0f, 0f, BackdropDepth);
            skyQuadTransform.localScale = new Vector3(frustumW * 1.18f, frustumH * 1.18f, 1f);

            Color horizonNow = Color.Lerp(currentBg.horizonFogColor, currentBg.mimicTintColor, mimicBlend * 0.50f);
            Shader.SetGlobalVector(HorizonFogColorGlobal, new Vector4(horizonNow.r, horizonNow.g, horizonNow.b, 1f));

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
                    scroll * 0.10f,
                    yawNorm,
                    currentBg.painterlyGrain));
                skyMat.SetFloat(MimicBlendProp, mimicBlend);
            }

            if (cloudMat) cloudMat.SetFloat(MimicBlendProp, mimicBlend);
            if (islandTopMat) islandTopMat.SetFloat(MimicBlendProp, mimicBlend);
            if (islandRockMat) islandRockMat.SetFloat(MimicBlendProp, mimicBlend);

            // Gentle parallax & slow painterly drift for Blender clouds and distant floating islands
            float breeze = currentBg.cloudDriftSpeed;
            for (int i = 0; i < props.Count; i++)
            {
                SkyPropSlot slot = props[i];
                if (!slot.transform) continue;

                Vector3 p = slot.baseLocalPos;
                float x = p.x;
                if (slot.isCloud && slot.wrapHalfX > 1f)
                {
                    float spanX = slot.wrapHalfX * 2f;
                    x = Mathf.Repeat(p.x + clock * slot.driftSpeedX * breeze + slot.wrapHalfX, spanX) - slot.wrapHalfX;
                    // Keep flank clouds strictly outside the board corridor even while drifting
                    if (!slot.isHorizon)
                    {
                        float minAbsX = Mathf.Abs(p.x) - 1.2f;
                        if (Mathf.Abs(x) < minAbsX) x = Mathf.Sign(p.x) * minAbsX;
                    }
                }
                else if (slot.isCloud)
                {
                    x = p.x + Mathf.Sin(clock * 0.18f + slot.bobPhase) * 0.85f;
                }

                float y = p.y + Mathf.Sin(clock * 0.45f + slot.bobPhase) * slot.bobAmp;
                float z = p.z;
                float loopAlpha = 1f;

                if (slot.parallaxZ > 0.001f && slot.zMax > slot.zMin + 1f)
                {
                    float spanZ = slot.zMax - slot.zMin;
                    z = slot.zMin + Mathf.Repeat((p.z - slot.zMin) - scroll * slot.parallaxZ, spanZ);
                    // Smooth fade near wrap ends so clouds never pop in or out
                    float edgeIn = Mathf.InverseLerp(slot.zMin, slot.zMin + 3.5f, z);
                    float edgeOut = Mathf.InverseLerp(slot.zMax, slot.zMax - 4.0f, z);
                    loopAlpha = Mathf.Clamp01(Mathf.Min(edgeIn, edgeOut));
                }

                slot.transform.localPosition = new Vector3(x, y, z);
                if (slot.isCloud && slot.renderer)
                {
                    propBlock.SetFloat(CloudHeightProp, slot.meshHeight);
                    propBlock.SetFloat(FadeAlphaProp, loopAlpha);
                    slot.renderer.SetPropertyBlock(propBlock);
                }
            }
        }

        int ComputeBuildSignature(BackgroundTheme bg)
        {
            unchecked
            {
                int h = bg.cloudSeed * 31 + bg.cloudClusterCount * 17 + bg.islandCount * 7 + boardColumns * 13;
                h = h * 31 + (bg.cloudModels != null ? bg.cloudModels.Length : 0);
                h = h * 31 + (bg.islandModels != null ? bg.islandModels.Length : 0);
                return h;
            }
        }

        void RebuildSkyProps(BackgroundTheme bg)
        {
            for (int i = 0; i < props.Count; i++)
                if (props[i].transform) Object.Destroy(props[i].transform.gameObject);
            props.Clear();

            var rng = new System.Random(bg.cloudSeed);
            float boardHalfW = boardColumns * 0.5f;

            // Gather Blender SM_Cloud_01..04 meshes (fallback to procedural puff only if none assigned)
            var cloudMeshes = ExtractMeshes(bg.cloudModels);
            if (cloudMeshes.Count == 0)
            {
                var fallback = BuildFallbackCloudMesh(bg.cloudSeed);
                owned.Add(fallback);
                cloudMeshes.Add(fallback);
            }

            // 1. Flank Clouds (SM_Cloud_01..04) placed inside the portrait frustum flanks — NEVER overlapping the track!
            //    At pitch 51 deg (cam y ~ +20.5, z ~ -10.5), visible sky beside the board lies at y = -5..-9, |x| = boardHalfW + 1.4..3.2
            int totalClouds = Mathf.Clamp(bg.cloudClusterCount, 6, 20);
            int horizonCloudCount = 5;
            int flankCount = Mathf.Max(6, totalClouds - horizonCloudCount);

            for (int i = 0; i < flankCount; i++)
            {
                bool rightSide = (i & 1) == 1;
                float side = rightSide ? 1f : -1f;
                float t = flankCount > 1 ? i / (float)(flankCount - 1) : 0.5f;
                float z = Mathf.Lerp(5.0f, 20.5f, t) + Range(rng, -0.6f, 0.6f);
                Mesh mesh = cloudMeshes[i % cloudMeshes.Count];
                // SM_Cloud_01..04 are 8..16m wide -> scale cleanly to 0.22..0.34 so they frame left & right edges inside portrait view!
                float scale = Mathf.Lerp(0.20f, 0.34f, t) * Range(rng, 0.90f, 1.10f);
                float meshHalfW = mesh.bounds.extents.x * scale;
                // Place cleanly OUTSIDE the projected board flank at depth y = -5.5..-8.5
                float x = side * (boardHalfW * 1.18f + 0.95f + meshHalfW * 0.72f + t * 0.65f);
                float y = Mathf.Lerp(-5.2f, -8.8f, t) + Range(rng, -0.35f, 0.35f);

                SpawnCloudMesh(mesh, $"SM_Cloud_Flank_{i}",
                    new Vector3(x, y, z),
                    Vector3.one * scale,
                    Range(rng, -14f, 14f),
                    driftSpeedX: 0f,
                    parallaxZ: bg.cloudParallax * Mathf.Lerp(1.1f, 0.7f, t),
                    zMin: 3.0f, zMax: 23.0f,
                    bobPhase: Range(rng, 0f, 6.28f),
                    bobAmp: Range(rng, 0.06f, 0.14f),
                    wrapHalfX: 0f,
                    isHorizon: false);
            }

            // 2. Horizon Cloud Bed (SM_Cloud_01..04) visibly glowing right below HUD behind the dissolving far rows!
            //    At pitch 51 deg, z = 19..26 & y = -6.5..-10.0 projects right to viewportY = 0.64..0.80 (cleanly below HUD!)
            for (int i = 0; i < horizonCloudCount; i++)
            {
                float t = horizonCloudCount > 1 ? i / (float)(horizonCloudCount - 1) : 0.5f;
                Mesh mesh = cloudMeshes[(i + 1) % cloudMeshes.Count];
                float scale = Mathf.Lerp(0.32f, 0.48f, (i % 2 == 0) ? 0.25f : 0.85f);
                float x = Mathf.Lerp(-4.8f, 4.8f, t) + Range(rng, -0.45f, 0.45f);
                float z = 19.5f + (i % 2) * 3.8f + Range(rng, 0f, 1.8f);
                float y = -6.8f - (i % 2) * 2.1f + Range(rng, -0.35f, 0.35f);

                SpawnCloudMesh(mesh, $"SM_Cloud_Horizon_{i}",
                    new Vector3(x, y, z),
                    new Vector3(scale * 1.10f, scale * 0.90f, scale),
                    Range(rng, -12f, 12f),
                    driftSpeedX: Range(rng, 0.14f, 0.26f) * ((i & 1) == 0 ? 1f : -1f),
                    parallaxZ: bg.cloudParallax * 0.22f,
                    zMin: 17.5f, zMax: 28.0f,
                    bobPhase: Range(rng, 0f, 6.28f),
                    bobAmp: 0.08f,
                    wrapHalfX: 8.5f,
                    isHorizon: true);
            }

            // 3. Distant Floating Islands (SM_Island_01..03) inside left/right portrait flanks & horizon for depth & parallax!
            //    SM_Island is 4..7m wide, 6..8.5m tall (pivot at bottom tip). Scale 0.22..0.34 -> 1.3..2.2m wide, 1.8..2.6m tall!
            if (bg.islandModels != null && bg.islandModels.Length > 0 && bg.islandCount > 0)
            {
                var validIslands = new List<GameObject>(bg.islandModels.Length);
                for (int i = 0; i < bg.islandModels.Length; i++)
                    if (bg.islandModels[i]) validIslands.Add(bg.islandModels[i]);

                int count = Mathf.Clamp(bg.islandCount, 0, 10);
                for (int i = 0; i < count && validIslands.Count > 0; i++)
                {
                    bool rightSide = (i & 1) == 1;
                    float side = rightSide ? 1f : -1f;
                    float t = count > 1 ? i / (float)(count - 1) : 0.5f;
                    GameObject prefab = validIslands[i % validIslands.Count];

                    float scale = Mathf.Lerp(0.18f, 0.27f, t) * Range(rng, 0.92f, 1.08f);
                    float z = Mathf.Lerp(13.0f, 23.0f, t) + Range(rng, -0.5f, 0.5f);
                    // Sits cleanly in the visible portrait sky strip outside the board edge (never overlaps track!)
                    float x = side * (boardHalfW * 1.15f + 1.35f + t * 0.85f);
                    // Elevated distant garden terraces tilted gently so cliff shelves & cypresses read in profile!
                    float y = Mathf.Lerp(-5.8f, -8.4f, t) + Range(rng, -0.35f, 0.35f);

                    SpawnIslandPrefab(prefab, $"SM_Island_{i}",
                        new Vector3(x, y, z),
                        Vector3.one * scale,
                        Range(rng, -35f, 35f),
                        parallaxZ: bg.islandParallax * Mathf.Lerp(1.1f, 0.65f, t),
                        zMin: 9.5f, zMax: 25.5f,
                        bobPhase: Range(rng, 0f, 6.28f),
                        bobAmp: Range(rng, 0.08f, 0.16f));
                }
            }
        }

        void SpawnCloudMesh(Mesh mesh, string name, Vector3 pos, Vector3 scale, float yawDeg,
            float driftSpeedX, float parallaxZ, float zMin, float zMax,
            float bobPhase, float bobAmp, float wrapHalfX, bool isHorizon)
        {
            var go = new GameObject(name);
            var t = go.transform;
            t.SetParent(propsRoot, false);
            t.localPosition = pos;
            t.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
            t.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            ConfigureRenderer(mr);
            if (cloudMat) mr.sharedMaterial = cloudMat;

            float height = Mathf.Max(1.0f, mesh.bounds.size.y);
            propBlock.SetFloat(CloudHeightProp, height);
            propBlock.SetFloat(FadeAlphaProp, 1f);
            mr.SetPropertyBlock(propBlock);

            props.Add(new SkyPropSlot
            {
                transform = t,
                renderer = mr,
                baseLocalPos = pos,
                driftSpeedX = driftSpeedX,
                parallaxZ = parallaxZ,
                zMin = zMin,
                zMax = zMax,
                bobPhase = bobPhase,
                bobAmp = bobAmp,
                wrapHalfX = wrapHalfX,
                meshHeight = height,
                isCloud = true,
                isHorizon = isHorizon
            });
        }

        void SpawnIslandPrefab(GameObject prefab, string name, Vector3 pos, Vector3 scale, float yawDeg,
            float parallaxZ, float zMin, float zMax, float bobPhase, float bobAmp)
        {
            var inst = Object.Instantiate(prefab, propsRoot);
            inst.name = name;
            var t = inst.transform;
            t.localPosition = pos;
            t.localRotation = Quaternion.Euler(22f, yawDeg, 0f);
            t.localScale = scale;

            foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true))
            {
                ConfigureRenderer(r);
                var mats = r.sharedMaterials;
                var mapped = new Material[mats.Length];
                for (int m = 0; m < mats.Length; m++)
                {
                    string matName = mats[m] ? mats[m].name : "";
                    bool isTop = matName.IndexOf("Top", StringComparison.OrdinalIgnoreCase) >= 0;
                    mapped[m] = isTop ? islandTopMat : islandRockMat;
                }
                r.sharedMaterials = mapped;
            }

            props.Add(new SkyPropSlot
            {
                transform = t,
                renderer = null,
                baseLocalPos = pos,
                driftSpeedX = 0f,
                parallaxZ = parallaxZ,
                zMin = zMin,
                zMax = zMax,
                bobPhase = bobPhase,
                bobAmp = bobAmp,
                wrapHalfX = 0f,
                meshHeight = 6f,
                isCloud = false,
                isHorizon = false
            });
        }

        static List<Mesh> ExtractMeshes(GameObject[] prefabs)
        {
            var list = new List<Mesh>();
            if (prefabs == null) return list;
            for (int i = 0; i < prefabs.Length; i++)
            {
                if (!prefabs[i]) continue;
                var mf = prefabs[i].GetComponentInChildren<MeshFilter>(true);
                if (mf && mf.sharedMesh) list.Add(mf.sharedMesh);
            }
            return list;
        }

        static Mesh BuildFallbackCloudMesh(int seed)
        {
            var rng = new System.Random(seed);
            Vector4[] puffs =
            {
                new Vector4( 0.0f,  1.2f,  0.0f, 2.2f),
                new Vector4(-1.8f,  0.8f,  0.2f, 1.7f),
                new Vector4( 1.9f,  0.9f, -0.2f, 1.8f),
                new Vector4(-0.6f,  2.1f, -0.1f, 1.5f),
                new Vector4( 0.8f,  1.9f,  0.2f, 1.4f)
            };
            const int latSegs = 10, lonSegs = 16;
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var tris = new List<int>();

            for (int p = 0; p < puffs.Length; p++)
            {
                Vector3 c = new Vector3(puffs[p].x, puffs[p].y, puffs[p].z);
                float r = puffs[p].w * Range(rng, 0.96f, 1.04f);
                int baseIdx = verts.Count;
                for (int lat = 0; lat <= latSegs; lat++)
                {
                    float theta = (lat / (float)latSegs) * Mathf.PI;
                    float sinT = Mathf.Sin(theta), cosT = Mathf.Cos(theta);
                    for (int lon = 0; lon <= lonSegs; lon++)
                    {
                        float phi = (lon / (float)lonSegs) * Mathf.PI * 2f;
                        Vector3 dir = new Vector3(sinT * Mathf.Cos(phi), cosT, sinT * Mathf.Sin(phi));
                        float y = Mathf.Max(0f, c.y + dir.y * r * 0.72f);
                        verts.Add(new Vector3(c.x + dir.x * r, y, c.z + dir.z * r * 0.85f));
                        norms.Add(dir.normalized);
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
            var mesh = new Mesh { name = "FallbackCloud" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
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
            if (propsRoot) Object.Destroy(propsRoot.gameObject);
            foreach (var asset in owned)
                if (asset) Object.Destroy(asset);
            owned.Clear();
            props.Clear();
        }
    }
}
