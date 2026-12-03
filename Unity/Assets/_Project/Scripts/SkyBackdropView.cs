using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Horse.Gameplay
{
    /// <summary>
    /// Renders a switchable BackgroundTheme (e.g. "Пэрриш") optimized for 60 FPS mobile:
    /// - Early-Z sky-gradient quad (Geometry+100, skipped behind all opaque geometry) that slowly shifts hue across the level
    /// - Opaque sculpted Blender SM_Cloud_01..04 clouds (zero alpha blending, fewer clusters) gliding past the board with depth parallax + own gentle wind drift
    /// - Opaque Blender SM_Island_01..03 floating islands streaming past with multi-layer depth parallax
    /// - Global shader environment vectors & seamless opaque board-to-horizon dissolve uniforms
    /// </summary>
    internal sealed class SkyBackdropView : IDisposable
    {
        struct SkyPropSlot
        {
            public Transform transform;
            public Vector3 baseLocalPos;
            public Vector3 baseScale;
            public float driftSpeedX;
            public float swayAmpX;
            public float parallaxZ;
            public float zMin;
            public float zMax;
            public float bobPhase;
            public float bobAmp;
            public float wrapHalfX;
            public bool isCloud;
            public bool isHorizon;
        }

        struct SkyMood
        {
            public Color zenith;
            public Color midSky;
            public Color horizonGlow;
            public Color sunCore;
            public Color abyss;
            public Color horizonFog;
            public Color cloudLit;
            public Color cloudMid;
            public Color cloudShadow;
            public Color keyLight;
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
        static readonly int SkyGradZenithGlobal = Shader.PropertyToID("_HorseSkyGradZenith");
        static readonly int SkyGradMidGlobal = Shader.PropertyToID("_HorseSkyGradMid");
        static readonly int SkyGradHorizonGlobal = Shader.PropertyToID("_HorseSkyGradHorizon");
        static readonly int SkyGradAbyssGlobal = Shader.PropertyToID("_HorseSkyGradAbyss");
        static readonly int SkyGradSunCoreGlobal = Shader.PropertyToID("_HorseSkyGradSunCore");
        static readonly int SkyGradSunPosGlobal = Shader.PropertyToID("_HorseSkyGradSunPos");
        static readonly int SkyGradParamsGlobal = Shader.PropertyToID("_HorseSkyGradParams");

        const float BackdropDepth = 64f;

        readonly Transform skyQuadTransform;
        readonly MeshRenderer skyQuadRenderer;
        readonly Transform propsRoot;
        readonly Mesh quadMesh;
        readonly List<Object> owned = new List<Object>();
        readonly List<SkyPropSlot> props = new List<SkyPropSlot>();
        readonly SkyMood[] moods = new SkyMood[4];

        Material skyMat;
        Material cloudMat;
        Material islandTopMat;
        Material islandRockMat;
        BackgroundTheme currentBg;
        Light activeKeyLight;
        int boardColumns = 5;
        int builtSignature = -1;
        float clock;
        bool visible;
        bool isMapMode;
        bool simpleClouds;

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

        public void SetSimpleClouds(bool simple)
        {
            if (simpleClouds == simple) return;
            simpleClouds = simple;
            if (currentBg && visible)
                RebuildSkyProps(currentBg);
        }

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
            activeKeyLight = keyLight;
            if (!bg)
            {
                SetVisible(false);
                return;
            }

            BuildSkyMoodCycle(bg);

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
                skyMat.SetColor(MimicTintColorProp, bg.mimicTintColor);
                skyMat.SetFloat(HorizonHeightProp, bg.horizonHeight);
                skyMat.SetFloat(HorizonBandWidthProp, bg.horizonBandWidth);
            }

            if (cloudMat)
            {
                cloudMat.SetColor(CloudRimProp, bg.cloudRimColor);
                cloudMat.SetFloat(CloudOpacityProp, bg.cloudOpacity);
                cloudMat.SetFloat(CloudHeightProp, 5.2f);
                cloudMat.SetColor(CloudMimicTintProp, bg.mimicTintColor);
                cloudMat.SetVector(CloudSunDirProp, sunDirVec);
            }

            if (islandTopMat && islandRockMat)
            {
                islandTopMat.SetColor(IslandColorProp, bg.islandTopColor);
                islandTopMat.SetColor(IslandShadowProp, Color.Lerp(bg.islandRockColor, bg.islandTopColor, 0.35f));
                islandTopMat.SetColor(IslandRimProp, bg.islandRimColor);
                islandTopMat.SetFloat(IslandRimStrengthProp, 0.65f);
                islandTopMat.SetFloat(IslandHazeProp, 0.48f);
                islandTopMat.SetVector(CloudSunDirProp, sunDirVec);
                islandTopMat.SetColor(CloudMimicTintProp, bg.mimicTintColor);

                islandRockMat.SetColor(IslandColorProp, bg.islandRockColor);
                islandRockMat.SetColor(IslandShadowProp, bg.islandShadowColor);
                islandRockMat.SetColor(IslandRimProp, bg.islandRimColor);
                islandRockMat.SetFloat(IslandRimStrengthProp, 0.50f);
                islandRockMat.SetFloat(IslandHazeProp, 0.54f);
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
                keyLight.intensity = fastMode ? bg.keyLightIntensity * 1.08f : bg.keyLightIntensity;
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

            ApplyMoodColors(moods[0], 0f);
            Shader.SetGlobalVector(HorizonFadeGlobal, new Vector4(bg.horizonFadeStartRow, bg.horizonFadeEndRow, bg.horizonAlphaStartRow, 1f));

            SetVisible(true);
        }

        void BuildSkyMoodCycle(BackgroundTheme bg)
        {
            // 0: Classic Maxfield Parrish Cobalt & Warm Gold (start of level)
            moods[0] = new SkyMood
            {
                zenith = bg.zenithColor,
                midSky = bg.midSkyColor,
                horizonGlow = bg.horizonGlowColor,
                sunCore = bg.sunCoreColor,
                abyss = bg.abyssSkyColor,
                horizonFog = bg.horizonFogColor,
                cloudLit = bg.cloudLitColor,
                cloudMid = bg.cloudMidColor,
                cloudShadow = bg.cloudShadowColor,
                keyLight = bg.keyLightColor
            };

            // 1: Gilded Amber-Violet Sunset (mid-early progression, deep surround so board pops)
            moods[1] = new SkyMood
            {
                zenith = new Color32(16, 12, 74, 255),
                midSky = new Color32(44, 34, 118, 255),
                horizonGlow = new Color32(216, 122, 68, 255),
                sunCore = new Color32(238, 194, 132, 255),
                abyss = new Color32(10, 9, 46, 255),
                horizonFog = new Color32(192, 134, 96, 255),
                cloudLit = new Color32(204, 152, 102, 255),
                cloudMid = new Color32(106, 88, 146, 255),
                cloudShadow = new Color32(28, 30, 92, 255),
                keyLight = new Color32(255, 198, 136, 255)
            };

            // 2: Surreal Sapphire-Rose Twilight (deeper into the dream)
            moods[2] = new SkyMood
            {
                zenith = new Color32(8, 14, 64, 255),
                midSky = new Color32(28, 46, 114, 255),
                horizonGlow = new Color32(206, 124, 106, 255),
                sunCore = new Color32(238, 200, 158, 255),
                abyss = new Color32(6, 10, 40, 255),
                horizonFog = new Color32(182, 138, 120, 255),
                cloudLit = new Color32(202, 160, 132, 255),
                cloudMid = new Color32(94, 102, 150, 255),
                cloudShadow = new Color32(20, 32, 86, 255),
                keyLight = new Color32(255, 208, 154, 255)
            };

            // 3: Luminous Cerulean & Champagne Dawn (loops gracefully back to mood 0!)
            moods[3] = new SkyMood
            {
                zenith = new Color32(6, 24, 88, 255),
                midSky = new Color32(16, 66, 138, 255),
                horizonGlow = new Color32(214, 160, 84, 255),
                sunCore = new Color32(240, 214, 156, 255),
                abyss = new Color32(6, 18, 56, 255),
                horizonFog = new Color32(190, 158, 108, 255),
                cloudLit = new Color32(206, 182, 124, 255),
                cloudMid = new Color32(96, 124, 168, 255),
                cloudShadow = new Color32(18, 48, 112, 255),
                keyLight = new Color32(255, 220, 156, 255)
            };
        }

        static SkyMood LerpMood(in SkyMood a, in SkyMood b, float t) => new SkyMood
        {
            zenith = Color.Lerp(a.zenith, b.zenith, t),
            midSky = Color.Lerp(a.midSky, b.midSky, t),
            horizonGlow = Color.Lerp(a.horizonGlow, b.horizonGlow, t),
            sunCore = Color.Lerp(a.sunCore, b.sunCore, t),
            abyss = Color.Lerp(a.abyss, b.abyss, t),
            horizonFog = Color.Lerp(a.horizonFog, b.horizonFog, t),
            cloudLit = Color.Lerp(a.cloudLit, b.cloudLit, t),
            cloudMid = Color.Lerp(a.cloudMid, b.cloudMid, t),
            cloudShadow = Color.Lerp(a.cloudShadow, b.cloudShadow, t),
            keyLight = Color.Lerp(a.keyLight, b.keyLight, t)
        };

        void ApplyMoodColors(in SkyMood m, float mimicBlend)
        {
            Color horizonNow = Color.Lerp(m.horizonFog, currentBg.mimicTintColor, mimicBlend * 0.50f);

            if (skyMat)
            {
                skyMat.SetColor(ZenithColorProp, m.zenith);
                skyMat.SetColor(MidSkyColorProp, m.midSky);
                skyMat.SetColor(HorizonGlowColorProp, m.horizonGlow);
                skyMat.SetColor(SunCoreColorProp, m.sunCore);
                skyMat.SetColor(AbyssSkyColorProp, m.abyss);
                skyMat.SetColor(SkyCloudLitProp, m.cloudLit);
                skyMat.SetColor(SkyCloudShadowProp, m.cloudShadow);
            }

            if (cloudMat)
            {
                cloudMat.SetColor(CloudLitProp, m.cloudLit);
                cloudMat.SetColor(CloudMidProp, m.cloudMid);
                cloudMat.SetColor(CloudShadowProp, m.cloudShadow);
                cloudMat.SetColor(CloudHorizonProp, horizonNow);
            }

            if (islandTopMat && islandRockMat)
            {
                islandTopMat.SetColor(CloudHorizonProp, horizonNow);
                islandRockMat.SetColor(CloudHorizonProp, horizonNow);
            }

            if (activeKeyLight)
                activeKeyLight.color = m.keyLight;

            Shader.SetGlobalVector(EnvZenithGlobal, new Vector4(m.midSky.linear.r, m.midSky.linear.g, m.midSky.linear.b, 1f));
            Shader.SetGlobalVector(EnvHorizonGlobal, new Vector4(m.horizonGlow.linear.r, m.horizonGlow.linear.g, m.horizonGlow.linear.b, 1f));
            Shader.SetGlobalVector(EnvNadirGlobal, new Vector4(m.abyss.linear.r, m.abyss.linear.g, m.abyss.linear.b, 1f));
            Shader.SetGlobalVector(HorizonFogColorGlobal, horizonNow.linear);
            Shader.SetGlobalVector(SkyGradZenithGlobal, m.zenith.linear);
            Shader.SetGlobalVector(SkyGradMidGlobal, m.midSky.linear);
            Shader.SetGlobalVector(SkyGradHorizonGlobal, m.horizonGlow.linear);
            Shader.SetGlobalVector(SkyGradAbyssGlobal, m.abyss.linear);
            Shader.SetGlobalVector(SkyGradSunCoreGlobal, m.sunCore.linear);
            Shader.SetGlobalVector(SkyGradParamsGlobal, new Vector4(currentBg.horizonHeight, currentBg.horizonBandWidth, mimicBlend, 1f));
        }

        public void SetMapMode(bool mapMode, float followZ = 0f, float offsetY = 0f)
        {
            isMapMode = mapMode;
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

            // Keep sky backdrop quad covering 100% of camera frustum at BackdropDepth (drawn AFTER opaque geometry -> Early-Z!)
            float frustumH = 2f * BackdropDepth * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float frustumW = frustumH * Mathf.Max(0.25f, cam.aspect);
            skyQuadTransform.localPosition = new Vector3(0f, 0f, BackdropDepth);
            skyQuadTransform.localScale = new Vector3(frustumW * 1.18f, frustumH * 1.18f, 1f);

            // Living sky: slowly evolve Parrish sky hue as the player journeys through the level/dream!
            float moodPos = Mathf.Repeat(scroll * 0.0085f + clock * 0.0032f, 1f) * moods.Length;
            int mIdxA = Mathf.FloorToInt(moodPos) % moods.Length;
            int mIdxB = (mIdxA + 1) % moods.Length;
            float mFrac = Mathf.SmoothStep(0f, 1f, moodPos - Mathf.Floor(moodPos));
            SkyMood liveMood = LerpMood(moods[mIdxA], moods[mIdxB], mFrac);
            ApplyMoodColors(liveMood, mimicBlend);

            if (skyMat)
            {
                float yawNorm = Mathf.DeltaAngle(0f, cam.transform.eulerAngles.y) / 90f;
                Vector4 sunPosVec = new Vector4(
                    currentBg.sunPosition.x - yawNorm * 0.14f,
                    currentBg.sunPosition.y,
                    currentBg.sunRadius,
                    Mathf.Max(0.35f, cam.aspect));
                skyMat.SetVector(SunPosProp, sunPosVec);
                Shader.SetGlobalVector(SkyGradSunPosGlobal, sunPosVec);
                skyMat.SetVector(DriftParamsProp, new Vector4(
                    clock * Mathf.Max(0.18f, currentBg.cloudDriftSpeed),
                    scroll * 0.16f,
                    yawNorm,
                    currentBg.painterlyGrain));
                skyMat.SetFloat(MimicBlendProp, mimicBlend);
            }

            if (cloudMat) cloudMat.SetFloat(MimicBlendProp, mimicBlend);
            if (islandTopMat) islandTopMat.SetFloat(MimicBlendProp, mimicBlend);
            if (islandRockMat) islandRockMat.SetFloat(MimicBlendProp, mimicBlend);

            // Living world props: clouds & islands stream past the board with true multi-layer parallax + gentle own drift!
            float breeze = Mathf.Max(0.22f, currentBg.cloudDriftSpeed);
            float boardHalfW = boardColumns * 0.5f;

            for (int i = 0; i < props.Count; i++)
            {
                SkyPropSlot slot = props[i];
                if (!slot.transform) continue;
                if (isMapMode && !slot.isCloud) continue;

                Vector3 p = slot.baseLocalPos;
                float x = p.x;
                if (slot.isCloud && slot.isHorizon && slot.wrapHalfX > 1f)
                {
                    // Horizon clouds drift continuously across the sunlit horizon sky
                    float spanX = slot.wrapHalfX * 2f;
                    x = Mathf.Repeat(p.x + clock * slot.driftSpeedX * breeze + slot.wrapHalfX, spanX) - slot.wrapHalfX;
                }
                else if (slot.isCloud)
                {
                    // Flank clouds gently sway on the breeze without ever intruding over the board track
                    float sway = Mathf.Sin(clock * 0.32f + slot.bobPhase) * slot.swayAmpX;
                    x = p.x + sway;
                    float minAbsX = boardHalfW * 1.15f + 1.05f;
                    if (Mathf.Abs(x) < minAbsX) x = Mathf.Sign(p.x) * minAbsX;
                }

                float y = p.y + Mathf.Sin(clock * 0.55f + slot.bobPhase) * slot.bobAmp;
                float z = p.z;
                float edgeScale = 1f;

                if (slot.parallaxZ > 0.001f && slot.zMax > slot.zMin + 1f)
                {
                    float spanZ = slot.zMax - slot.zMin;
                    // Scroll past camera as knight advances (closer layers move faster, distant slower!) + subtle constant cruise
                    float travel = scroll * slot.parallaxZ + (slot.isCloud ? clock * 0.08f * slot.parallaxZ : 0f);
                    z = slot.zMin + Mathf.Repeat((p.z - slot.zMin) - travel, spanZ);

                    // Opaque seamless fade-in/fade-out via smooth scale taper at far horizon & near wrap edges (zero alpha blend!)
                    float edgeIn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(slot.zMin, slot.zMin + 3.2f, z));
                    float edgeOut = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(slot.zMax, slot.zMax - 3.8f, z));
                    edgeScale = Mathf.Min(edgeIn, edgeOut);
                }

                bool active = edgeScale > 0.025f;
                if (slot.transform.gameObject.activeSelf != active)
                    slot.transform.gameObject.SetActive(active);
                if (!active) continue;

                slot.transform.localPosition = new Vector3(x, y, z);
                slot.transform.localScale = slot.baseScale * edgeScale;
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

            var cloudMeshes = ExtractMeshes(bg.cloudModels);
            if (cloudMeshes.Count == 0)
            {
                var fallback = BuildFallbackCloudMesh(bg.cloudSeed);
                owned.Add(fallback);
                cloudMeshes.Add(fallback);
            }

            // Light mode ("Лёгкий" for Galaxy A06): simplified cloud layer (2 flank + 1 horizon, 2 islands)
            int totalClouds = simpleClouds ? 3 : Mathf.Clamp(bg.cloudClusterCount, 5, 9);
            int horizonCloudCount = simpleClouds ? 1 : 3;
            int flankCount = simpleClouds ? 2 : Mathf.Clamp(totalClouds - horizonCloudCount, 3, 6);

            // 1. Flank Clouds gliding visibly past the board (nearer clouds faster, mid clouds gentler)
            for (int i = 0; i < flankCount; i++)
            {
                bool rightSide = (i & 1) == 1;
                float side = rightSide ? 1f : -1f;
                bool nearLayer = i < 2;
                float t = flankCount > 1 ? i / (float)(flankCount - 1) : 0.5f;

                float z = Mathf.Lerp(4.5f, 21.5f, t) + Range(rng, -0.8f, 0.8f);
                Mesh mesh = cloudMeshes[i % cloudMeshes.Count];
                float scale = (nearLayer ? 0.24f : 0.30f) * Range(rng, 0.92f, 1.08f);
                float meshHalfW = mesh.bounds.extents.x * scale;
                float x = side * (boardHalfW * 1.18f + (nearLayer ? 1.00f : 1.55f) + meshHalfW * 0.68f);
                float y = nearLayer ? Range(rng, -5.0f, -6.2f) : Range(rng, -6.8f, -8.4f);

                // Near clouds stream past noticeably faster than distant ones (clear living parallax!)
                float parallax = nearLayer ? 0.64f : 0.36f;

                SpawnCloudMesh(mesh, $"SM_Cloud_Flank_{i}",
                    new Vector3(x, y, z),
                    Vector3.one * scale,
                    Range(rng, -14f, 14f),
                    driftSpeedX: 0f,
                    swayAmpX: Range(rng, 0.45f, 0.80f),
                    parallaxZ: parallax,
                    zMin: 1.5f, zMax: 24.5f,
                    bobPhase: Range(rng, 0f, 6.28f),
                    bobAmp: Range(rng, 0.08f, 0.16f),
                    wrapHalfX: 0f,
                    isHorizon: false);
            }

            // 2. Horizon Cloud Bed (3 sculpted opaque clouds drifting lazily above/flanking the glowing horizon — never behind dissolved board rows!)
            for (int i = 0; i < horizonCloudCount; i++)
            {
                float t = horizonCloudCount > 1 ? i / (float)(horizonCloudCount - 1) : 0.5f;
                Mesh mesh = cloudMeshes[(i + 1) % cloudMeshes.Count];
                float scale = i == 1 ? 0.36f : 0.34f;
                float x = i == 0 ? -4.8f : i == 1 ? 0.4f : 4.8f;
                float z = i == 1 ? 26.5f : 21.5f;
                float y = i == 1 ? -4.2f : -6.6f;

                SpawnCloudMesh(mesh, $"SM_Cloud_Horizon_{i}",
                    new Vector3(x, y, z),
                    new Vector3(scale * 1.12f, scale * 0.90f, scale),
                    Range(rng, -10f, 10f),
                    driftSpeedX: Range(rng, 0.38f, 0.62f) * ((i & 1) == 0 ? 1f : -1f),
                    swayAmpX: 0f,
                    parallaxZ: 0.14f,
                    zMin: 18.5f, zMax: 29.0f,
                    bobPhase: Range(rng, 0f, 6.28f),
                    bobAmp: 0.09f,
                    wrapHalfX: 8.8f,
                    isHorizon: true);
            }

            // 3. Distant Floating Islands (4 sculpted islands streaming past with depth parallax)
            if (bg.islandModels != null && bg.islandModels.Length > 0 && bg.islandCount > 0)
            {
                var validIslands = new List<GameObject>(bg.islandModels.Length);
                for (int i = 0; i < bg.islandModels.Length; i++)
                    if (bg.islandModels[i]) validIslands.Add(bg.islandModels[i]);

                int count = simpleClouds ? Mathf.Min(2, bg.islandCount) : Mathf.Clamp(bg.islandCount, 0, 5);
                for (int i = 0; i < count && validIslands.Count > 0; i++)
                {
                    bool rightSide = (i & 1) == 1;
                    float side = rightSide ? 1f : -1f;
                    bool nearLayer = i < 2;
                    float t = count > 1 ? i / (float)(count - 1) : 0.5f;
                    GameObject prefab = validIslands[i % validIslands.Count];

                    float scale = (nearLayer ? 0.24f : 0.19f) * Range(rng, 0.94f, 1.06f);
                    float z = Mathf.Lerp(9.0f, 23.0f, t);
                    float x = side * (boardHalfW * 1.16f + (nearLayer ? 1.45f : 2.15f));
                    float y = nearLayer ? -6.0f : -8.0f;

                    SpawnIslandPrefab(prefab, $"SM_Island_{i}",
                        new Vector3(x, y, z),
                        Vector3.one * scale,
                        Range(rng, -30f, 30f),
                        parallaxZ: nearLayer ? 0.44f : 0.22f,
                        zMin: 5.5f, zMax: 25.5f,
                        bobPhase: Range(rng, 0f, 6.28f),
                        bobAmp: Range(rng, 0.10f, 0.18f));
                }
            }
        }

        void SpawnCloudMesh(Mesh mesh, string name, Vector3 pos, Vector3 scale, float yawDeg,
            float driftSpeedX, float swayAmpX, float parallaxZ, float zMin, float zMax,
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

            props.Add(new SkyPropSlot
            {
                transform = t,
                baseLocalPos = pos,
                baseScale = scale,
                driftSpeedX = driftSpeedX,
                swayAmpX = swayAmpX,
                parallaxZ = parallaxZ,
                zMin = zMin,
                zMax = zMax,
                bobPhase = bobPhase,
                bobAmp = bobAmp,
                wrapHalfX = wrapHalfX,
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
                baseLocalPos = pos,
                baseScale = scale,
                driftSpeedX = 0f,
                swayAmpX = 0f,
                parallaxZ = parallaxZ,
                zMin = zMin,
                zMax = zMax,
                bobPhase = bobPhase,
                bobAmp = bobAmp,
                wrapHalfX = 0f,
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
            const int latSegs = 8, lonSegs = 12;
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
