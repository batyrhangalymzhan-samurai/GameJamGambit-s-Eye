using System;
using System.Collections.Generic;
using Horse.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Horse.Gameplay
{
    /// <summary>
    /// 3D Floating-Island Level Map for Chapter 1 (20 levels ascending through the Dream sky).
    /// Uses Blender SM_LevelIsland (1..19), SM_LevelIsland_Boss (20), SM_LevelPath, and SM_Star,
    /// attaching numbers and 3D stars directly to *_Socket_Number and *_Socket_Star_1..3.
    /// </summary>
    internal sealed class LevelMapView : IDisposable
    {
        const int NodeCount = 20;
        const float StepZ = 3.25f;
        const float MaxScrollZ = (NodeCount - 1) * StepZ;
        const float NormalPlateauHeight = 1.25f;
        const float BossPlateauHeight = 1.90f;
        const float NormalPlateauRadius = 0.90f;
        const float BossPlateauRadius = 1.45f;

        static readonly int ColorProp = Shader.PropertyToID("_Color");
        static readonly int EmissionProp = Shader.PropertyToID("_EmissionColor");
        static readonly int RimColorProp = Shader.PropertyToID("_RimColor");
        static readonly int RimStrengthProp = Shader.PropertyToID("_RimStrength");
        static readonly int BacklightStrengthProp = Shader.PropertyToID("_BacklightStrength");
        static readonly int MetallicProp = Shader.PropertyToID("_Metallic");
        static readonly int SmoothnessProp = Shader.PropertyToID("_Smoothness");
        static readonly int ShadeMinProp = Shader.PropertyToID("_ShadeMin");
        static readonly int RimPowerProp = Shader.PropertyToID("_RimPower");
        static readonly int FalloffProp = Shader.PropertyToID("_Falloff");
        static readonly int IslandShadowProp = Shader.PropertyToID("_ShadowColor");
        static readonly int IslandRimProp = Shader.PropertyToID("_RimColor");
        static readonly int IslandHorizonProp = Shader.PropertyToID("_HorizonColor");
        static readonly int IslandHazeProp = Shader.PropertyToID("_HazeStrength");
        static readonly int IslandSunDirProp = Shader.PropertyToID("_SunDir");

        enum IslandMatRole { Rock, LevelTop, LevelPlate, Trim, SocketCup }

        sealed class IslandNode
        {
            public Transform root;
            public Transform islandVisual;
            public Transform numberSocket;
            public Transform[] starSockets = new Transform[3];
            public Transform[] starModels = new Transform[3];
            public Transform haloPool;
            public readonly List<(MeshRenderer renderer, int matIndex, IslandMatRole role)> renderers =
                new List<(MeshRenderer, int, IslandMatRole)>(8);
            public Vector3 basePos;
            public float plateauRadius;
            public float bobPhase;
            public bool isBoss;
            public bool completed;
            public bool unlocked;
            public int stars;
            public float nudgeTimer;
        }

        sealed class PathSegment
        {
            public Transform transform;
            public int fromIndex;
            public readonly List<(MeshRenderer renderer, int matIndex, bool isGlow)> renderers =
                new List<(MeshRenderer, int, bool)>(4);
            public Vector3 basePos;
            public Vector3 baseScale;
        }

        readonly Transform mapRoot;
        readonly IslandNode[] nodes = new IslandNode[NodeCount];
        readonly List<PathSegment> pathSegments = new List<PathSegment>(NodeCount - 1);
        readonly List<Object> owned = new List<Object>();
        readonly Transform knightMarker;
        readonly Transform knightShadow;
        readonly Transform selectionRing;
        readonly MeshRenderer selectionRingRenderer;

        // Reusable shared materials (SRP Batcher friendly, zero per-frame allocations)
        readonly Material goldIslandRockMat, currentIslandRockMat, lockedIslandRockMat;
        readonly Material goldLevelTopMat, currentLevelTopMat, lockedLevelTopMat;
        readonly Material plateGoldMat, plateCurrentMat, plateLockedMat;
        readonly Material trimGoldMat, trimLockedMat, socketCupMat;
        readonly Material starLitMat;
        readonly Material pathGoldMat, pathLockedMat;
        readonly Material haloGoldMat, selectionPoolMat;
        readonly MaterialPropertyBlock pulseBlock = new MaterialPropertyBlock();

        bool visible;
        float clock;
        float scrollZ;
        float targetScrollZ;
        float scrollVelocity;
        bool dragging;
        int currentFrontierIndex;
        int selectedIndex;

        public bool Visible => visible;
        public int SelectedIndex => selectedIndex;
        public int CurrentFrontierIndex => currentFrontierIndex;
        public float ScrollZ => scrollZ;
        public float MaxScroll => MaxScrollZ;

        public LevelMapView(Transform parent, ThemeData dreamTheme, BackgroundTheme bgTheme)
        {
            mapRoot = new GameObject("LevelMap3D").transform;
            mapRoot.SetParent(parent, false);

            Shader surfaceShader = Shader.Find("Horse/Ride Surface");
            Shader islandShader = (bgTheme && bgTheme.islandShader) ? bgTheme.islandShader : Shader.Find("Horse/Dream Island");
            Shader poolShader = (dreamTheme && dreamTheme.lightPoolShader) ? dreamTheme.lightPoolShader : Shader.Find("Horse/Ride Light Pool");

            Color horizonCol = bgTheme ? bgTheme.horizonFogColor : new Color32(238, 202, 138, 255);
            Vector4 sunDir = new Vector4(.28f, .52f, .80f, 0f);
            if (bgTheme)
            {
                Vector3 fwd = -(Quaternion.Euler(bgTheme.keyLightAngles) * Vector3.forward);
                sunDir = new Vector4(fwd.x, fwd.y, fwd.z, 0f);
            }

            // Island rock cones (M_IslandRock) — muted Parrish slate-cobalt with crisp value contrast
            goldIslandRockMat = MakeIslandMat("MapIsland_GoldRock", islandShader,
                new Color32(74, 84, 134, 255), new Color32(22, 30, 68, 255), new Color32(236, 198, 120, 255), horizonCol, sunDir, .62f, .24f);
            currentIslandRockMat = MakeIslandMat("MapIsland_CurrentRock", islandShader,
                new Color32(58, 80, 144, 255), new Color32(18, 30, 74, 255), new Color32(240, 210, 140, 255), horizonCol, sunDir, .72f, .18f);
            lockedIslandRockMat = MakeIslandMat("MapIsland_LockedRock", islandShader,
                new Color32(32, 46, 92, 255), new Color32(12, 20, 52, 255), new Color32(110, 136, 196, 255), horizonCol, sunDir, .28f, .38f);

            // Plateau top ring (M_LevelTop / M_IslandTop) — antique gilded bronze-gold instead of neon yellow!
            goldLevelTopMat = MakeSurfaceMat("MapTop_Gold", surfaceShader,
                new Color32(218, 174, 78, 255), .32f, ScaleHdr(new Color32(210, 152, 46, 255), .10f),
                new Color32(244, 224, 168, 255), 2.8f, .44f, .64f, .78f);
            currentLevelTopMat = MakeSurfaceMat("MapTop_Current", surfaceShader,
                new Color32(138, 158, 214, 255), .38f, ScaleHdr(new Color32(236, 204, 126, 255), .14f),
                new Color32(246, 236, 196, 255), 2.4f, .58f, .14f, .72f);
            lockedLevelTopMat = MakeSurfaceMat("MapTop_Locked", surfaceShader,
                new Color32(52, 66, 114, 255), .28f, Color.black,
                new Color32(118, 142, 202, 255), 3.0f, .26f, .06f, .48f);

            // Center ivory number plate (M_LevelPlate)
            plateGoldMat = MakeSurfaceMat("MapPlate_Gold", surfaceShader,
                new Color32(238, 228, 204, 255), .46f, ScaleHdr(new Color32(236, 204, 134, 255), .06f),
                new Color32(248, 240, 216, 255), 3.0f, .28f, .08f, .72f);
            plateCurrentMat = MakeSurfaceMat("MapPlate_Current", surfaceShader,
                new Color32(244, 238, 222, 255), .52f, ScaleHdr(new Color32(242, 216, 148, 255), .22f),
                new Color32(252, 246, 228, 255), 2.6f, .44f, .05f, .76f);
            plateLockedMat = MakeSurfaceMat("MapPlate_Locked", surfaceShader,
                new Color32(98, 114, 156, 255), .34f, Color.black,
                new Color32(142, 162, 208, 255), 3.2f, .20f, .04f, .50f);

            // Gold rim & socket rings (M_Trim) and sunken socket cups (M_StoneDark)
            trimGoldMat = MakeSurfaceMat("MapTrim_Gold", surfaceShader,
                new Color32(224, 174, 68, 255), .34f, ScaleHdr(new Color32(220, 160, 48, 255), .08f),
                new Color32(246, 228, 178, 255), 2.6f, .46f, .82f, .82f);
            trimLockedMat = MakeSurfaceMat("MapTrim_Locked", surfaceShader,
                new Color32(84, 102, 152, 255), .28f, Color.black,
                new Color32(138, 162, 212, 255), 3.0f, .24f, .40f, .62f);
            socketCupMat = MakeSurfaceMat("MapSocket_Cup", surfaceShader,
                new Color32(16, 22, 48, 255), .22f, Color.black,
                new Color32(72, 96, 148, 255), 3.2f, .16f, .08f, .50f);

            // Faceted 3D Reward Star (SM_Star -> M_Star)
            Color starGold = new Color32(236, 186, 68, 255);
            starLitMat = MakeSurfaceMat("MapStar_Lit", surfaceShader,
                starGold, .42f, ScaleHdr(starGold, .38f),
                new Color32(250, 236, 186, 255), 2.2f, .52f, .84f, .88f);

            // Glowing path strip (SM_LevelPath -> M_PathGlow)
            Color pathGold = new Color32(238, 198, 106, 255);
            pathGoldMat = MakeSurfaceMat("MapPath_Gold", surfaceShader,
                pathGold, .64f, ScaleHdr(pathGold, .58f),
                new Color32(250, 238, 198, 255), 2.4f, .44f, .30f, .78f);
            Color pathBlue = new Color32(94, 128, 198, 255);
            pathLockedMat = MakeSurfaceMat("MapPath_Locked", surfaceShader,
                pathBlue, .42f, ScaleHdr(pathBlue, .18f),
                new Color32(152, 178, 230, 255), 2.8f, .28f, .08f, .62f);

            haloGoldMat = MakePoolMat("MapHalo_Gold", poolShader, new Color32(255, 212, 92, 255), .55f, 2.25f);
            selectionPoolMat = MakePoolMat("MapHalo_Select", poolShader, new Color32(255, 244, 186, 255), .72f, 1.95f);

            GameObject islandPrefab = dreamTheme ? dreamTheme.levelIslandModel : null;
            GameObject bossPrefab = dreamTheme ? dreamTheme.levelIslandBossModel : null;
            GameObject pathPrefab = dreamTheme ? dreamTheme.levelPathModel : null;
            GameObject starPrefab = dreamTheme ? dreamTheme.levelStarModel : null;
            Mesh quadMesh = BuildQuadMesh();
            owned.Add(quadMesh);

            // 1. Build the 20 Chapter 1 floating island nodes (Levels 1-19: SM_LevelIsland, Level 20: SM_LevelIsland_Boss)
            for (int i = 0; i < NodeCount; i++)
            {
                bool isBoss = i == NodeCount - 1;
                Vector3 pos = ComputeNodePosition(i);
                var nodeGo = new GameObject($"MapLevel_{i + 1:D2}");
                var nodeRoot = nodeGo.transform;
                nodeRoot.SetParent(mapRoot, false);
                nodeRoot.localPosition = pos;

                var node = new IslandNode
                {
                    root = nodeRoot,
                    basePos = pos,
                    plateauRadius = isBoss ? BossPlateauRadius : NormalPlateauRadius,
                    bobPhase = i * 0.85f,
                    isBoss = isBoss
                };

                GameObject prefab = isBoss && bossPrefab ? bossPrefab : islandPrefab;
                if (prefab)
                {
                    var inst = Object.Instantiate(prefab, nodeRoot);
                    inst.name = isBoss ? "SM_LevelIsland_Boss" : "SM_LevelIsland";
                    var it = inst.transform;
                    // Pivot is at rock bottom tip -> shift down by plateau height so all plateaus sit level at y = 0!
                    it.localPosition = new Vector3(0f, isBoss ? -BossPlateauHeight : -NormalPlateauHeight, 0f);
                    it.localRotation = Quaternion.identity;
                    it.localScale = Vector3.one;
                    node.islandVisual = it;

                    foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        ConfigureRenderer(r);
                        var mats = r.sharedMaterials;
                        for (int m = 0; m < mats.Length; m++)
                        {
                            string mn = mats[m] ? mats[m].name : "";
                            IslandMatRole role = ClassifyIslandRole(mn);
                            node.renderers.Add((r, m, role));
                        }
                    }

                    // Discover Blender empties: *_Socket_Number and *_Socket_Star_1..3
                    node.numberSocket = FindChildBySuffix(it, "_Socket_Number");
                    for (int s = 0; s < 3; s++)
                        node.starSockets[s] = FindChildBySuffix(it, $"_Socket_Star_{s + 1}");
                }

                // Fallback synthetic sockets if model ever omitted them
                if (!node.numberSocket)
                {
                    var fallbackNum = new GameObject("Fallback_Socket_Number").transform;
                    fallbackNum.SetParent(nodeRoot, false);
                    fallbackNum.localPosition = new Vector3(0f, .03f, 0f);
                    node.numberSocket = fallbackNum;
                }

                // Attach 3D SM_Star instances directly into *_Socket_Star_1..3!
                for (int s = 0; s < 3; s++)
                {
                    Transform sock = node.starSockets[s];
                    if (!sock)
                    {
                        var fb = new GameObject($"Fallback_Socket_Star_{s + 1}").transform;
                        fb.SetParent(nodeRoot, false);
                        fb.localPosition = new Vector3((s - 1) * .36f, .02f, -.58f);
                        sock = fb;
                        node.starSockets[s] = sock;
                    }

                    if (starPrefab)
                    {
                        var starInst = Object.Instantiate(starPrefab, sock);
                        starInst.name = $"SM_Star_{s + 1}";
                        var st = starInst.transform;
                        st.localPosition = new Vector3(0f, .01f, 0f);
                        // Tilt back around +X so the faceted 5-point front face points squarely up at the 42-deg map camera!
                        st.localRotation = Quaternion.Euler(50f, 0f, 0f);
                        st.localScale = Vector3.one * (isBoss ? 1.38f : 1.16f);
                        foreach (var sr in starInst.GetComponentsInChildren<MeshRenderer>(true))
                        {
                            ConfigureRenderer(sr);
                            var smats = new Material[sr.sharedMaterials.Length];
                            for (int m = 0; m < smats.Length; m++) smats[m] = starLitMat;
                            sr.sharedMaterials = smats;
                        }
                        starInst.SetActive(false);
                        node.starModels[s] = st;
                    }
                }

                // Soft glowing aura halo pool atop the current frontier island
                var haloGo = new GameObject("Halo");
                var ht = haloGo.transform;
                ht.SetParent(nodeRoot, false);
                ht.localPosition = new Vector3(0f, .04f, 0f);
                ht.localRotation = Quaternion.Euler(90f, 0f, 0f);
                float hDiam = isBoss ? 3.2f : 2.2f;
                ht.localScale = new Vector3(hDiam, hDiam, 1f);
                haloGo.AddComponent<MeshFilter>().sharedMesh = quadMesh;
                var hRend = haloGo.AddComponent<MeshRenderer>();
                ConfigureRenderer(hRend);
                hRend.sharedMaterial = haloGoldMat;
                haloGo.SetActive(false);
                node.haloPool = ht;

                nodes[i] = node;
            }

            // 2. Connect every adjacent island pair with Blender SM_LevelPath (19 clean segments instead of 114 beads!)
            for (int i = 0; i < NodeCount - 1; i++)
            {
                Vector3 pa = nodes[i].basePos;
                Vector3 pb = nodes[i + 1].basePos;
                Vector3 delta = pb - pa;
                float dist = delta.magnitude;
                Vector3 dir = dist > .001f ? delta / dist : Vector3.forward;

                float rA = nodes[i].plateauRadius * .94f;
                float rB = nodes[i + 1].plateauRadius * .94f;
                float segLen = Mathf.Max(.25f, dist - rA - rB);
                Vector3 start = pa + dir * rA + new Vector3(0f, -.045f, 0f);

                if (pathPrefab)
                {
                    var segInst = Object.Instantiate(pathPrefab, mapRoot);
                    segInst.name = $"SM_LevelPath_{i + 1:D2}";
                    var pt = segInst.transform;
                    pt.localPosition = start;
                    pt.localRotation = Quaternion.LookRotation(dir, Vector3.up);
                    pt.localScale = new Vector3(1.15f, 1.0f, segLen);

                    var seg = new PathSegment
                    {
                        transform = pt,
                        fromIndex = i,
                        basePos = start,
                        baseScale = pt.localScale
                    };

                    foreach (var r in segInst.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        ConfigureRenderer(r);
                        var mats = r.sharedMaterials;
                        for (int m = 0; m < mats.Length; m++)
                        {
                            string mn = mats[m] ? mats[m].name : "";
                            bool isGlow = mn.IndexOf("Glow", StringComparison.OrdinalIgnoreCase) >= 0;
                            seg.renderers.Add((r, m, isGlow));
                        }
                    }
                    pathSegments.Add(seg);
                }
            }

            // 3. Selection glow ring highlighting whichever island the player tapped
            var selGo = new GameObject("SelectionRing");
            selectionRing = selGo.transform;
            selectionRing.SetParent(mapRoot, false);
            selectionRing.localRotation = Quaternion.Euler(90f, 0f, 0f);
            selectionRing.localScale = new Vector3(2.45f, 2.45f, 1f);
            selGo.AddComponent<MeshFilter>().sharedMesh = quadMesh;
            selectionRingRenderer = selGo.AddComponent<MeshRenderer>();
            ConfigureRenderer(selectionRingRenderer);
            selectionRingRenderer.sharedMaterial = selectionPoolMat;

            // 4. 3D Hero Knight standing on the current frontier island's _Socket_Number
            if (dreamTheme && dreamTheme.horseModel)
            {
                var kInst = Object.Instantiate(dreamTheme.horseModel, mapRoot);
                kInst.name = "MapKnightMarker";
                knightMarker = kInst.transform;
                knightMarker.localScale = Vector3.one * .90f;
                knightMarker.localRotation = Quaternion.Euler(0f, -125f, 0f);
                var bodyMat = MakeSurfaceMat("MapKnight_Body", surfaceShader,
                    dreamTheme.knightBodyColor.a > 0 ? dreamTheme.knightBodyColor : new Color32(248, 241, 226, 255),
                    .25f, Color.black, ScaleHdr(new Color32(255, 228, 152, 255), 1.45f), 2.3f, .65f, 0f, .88f);
                bodyMat.SetFloat(BacklightStrengthProp, 1.48f);
                var goldMat = MakeSurfaceMat("MapKnight_Gold", surfaceShader,
                    dreamTheme.knightAccentColor.a > 0 ? dreamTheme.knightAccentColor : new Color32(255, 188, 56, 255),
                    .35f, ScaleHdr(new Color32(255, 188, 56, 255), .06f),
                    ScaleHdr(new Color(1f, .82f, .42f, 1f), 1.35f), 2.3f, .58f, .86f, .84f);
                goldMat.SetFloat(BacklightStrengthProp, 1.20f);
                foreach (var r in kInst.GetComponentsInChildren<MeshRenderer>(true))
                {
                    ConfigureRenderer(r);
                    var mats = r.sharedMaterials;
                    var mapped = new Material[mats.Length];
                    for (int m = 0; m < mats.Length; m++)
                    {
                        string mn = mats[m] ? mats[m].name : "";
                        mapped[m] = mn.IndexOf("Accent", StringComparison.OrdinalIgnoreCase) >= 0 ? goldMat : bodyMat;
                    }
                    r.sharedMaterials = mapped;
                }

                // Soft projected blob shadow grounding MapKnightMarker on the frontier island plate
                Shader shadowShader = (dreamTheme && dreamTheme.blobShadowShader) ? dreamTheme.blobShadowShader : Shader.Find("Horse/Ride Blob Shadow");
                if (shadowShader)
                {
                    var sMat = new Material(shadowShader) { name = "MapKnightBlobShadow" };
                    sMat.SetColor(ColorProp, new Color(.022f, .036f, .130f, .78f));
                    sMat.SetFloat(FalloffProp, 1.95f);
                    owned.Add(sMat);
                    var shGo = new GameObject("MapKnightShadow");
                    knightShadow = shGo.transform;
                    knightShadow.SetParent(mapRoot, false);
                    float shadowYaw = bgTheme ? bgTheme.keyLightAngles.y : 112f;
                    knightShadow.localRotation = Quaternion.Euler(90f, shadowYaw, 0f);
                    knightShadow.localScale = new Vector3(.96f, 1.54f, 1f);
                    shGo.AddComponent<MeshFilter>().sharedMesh = quadMesh;
                    var shR = shGo.AddComponent<MeshRenderer>();
                    ConfigureRenderer(shR);
                    shR.sharedMaterial = sMat;
                }
            }

            SetVisible(false);
        }

        static IslandMatRole ClassifyIslandRole(string matName)
        {
            if (string.IsNullOrEmpty(matName)) return IslandMatRole.Rock;
            if (matName.IndexOf("Plate", StringComparison.OrdinalIgnoreCase) >= 0) return IslandMatRole.LevelPlate;
            if (matName.IndexOf("Trim", StringComparison.OrdinalIgnoreCase) >= 0) return IslandMatRole.Trim;
            if (matName.IndexOf("StoneDark", StringComparison.OrdinalIgnoreCase) >= 0) return IslandMatRole.SocketCup;
            if (matName.IndexOf("Top", StringComparison.OrdinalIgnoreCase) >= 0) return IslandMatRole.LevelTop;
            return IslandMatRole.Rock;
        }

        static Transform FindChildBySuffix(Transform parent, string suffix)
        {
            if (!parent) return null;
            foreach (Transform t in parent.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    return t;
            }
            return null;
        }

        public void SetVisible(bool show)
        {
            visible = show;
            if (mapRoot) mapRoot.gameObject.SetActive(show);
        }

        public void SyncProgress(IReadOnlyList<LevelDefinition> chapter, PlayerProgress progress)
        {
            if (chapter == null || progress == null) return;
            currentFrontierIndex = 0;
            for (int i = 0; i < NodeCount && i < chapter.Count; i++)
            {
                if (!progress.IsCompleted(chapter[i].Id))
                {
                    currentFrontierIndex = i;
                    break;
                }
                currentFrontierIndex = i;
            }

            for (int i = 0; i < NodeCount && i < chapter.Count; i++)
            {
                IslandNode node = nodes[i];
                LevelDefinition lvl = chapter[i];
                bool completed = progress.IsCompleted(lvl.Id);
                bool unlocked = progress.IsUnlocked(chapter, i);
                int stars = progress.StarsOf(lvl.Id);
                bool isCurrent = i == currentFrontierIndex;

                node.completed = completed;
                node.unlocked = unlocked;
                node.stars = stars;

                Material rockMat = isCurrent ? currentIslandRockMat : completed ? goldIslandRockMat : lockedIslandRockMat;
                Material topMat = isCurrent ? currentLevelTopMat : completed ? goldLevelTopMat : lockedLevelTopMat;
                Material plateMat = isCurrent ? plateCurrentMat : completed ? plateGoldMat : plateLockedMat;
                Material trimMat = (completed || isCurrent || unlocked) ? trimGoldMat : trimLockedMat;

                for (int r = 0; r < node.renderers.Count; r++)
                {
                    var (mr, idx, role) = node.renderers[r];
                    if (!mr) continue;
                    var mats = mr.sharedMaterials;
                    if (idx >= 0 && idx < mats.Length)
                    {
                        mats[idx] = role switch
                        {
                            IslandMatRole.LevelTop => topMat,
                            IslandMatRole.LevelPlate => plateMat,
                            IslandMatRole.Trim => trimMat,
                            IslandMatRole.SocketCup => socketCupMat,
                            _ => rockMat
                        };
                        mr.sharedMaterials = mats;
                    }
                    mr.SetPropertyBlock(null);
                }

                if (node.haloPool)
                    node.haloPool.gameObject.SetActive(isCurrent);

                // Show real 3D SM_Star inside *_Socket_Star_1..3 for each earned star (empty dark socket cup stays visible when unearned!)
                for (int s = 0; s < 3; s++)
                {
                    if (node.starModels[s])
                        node.starModels[s].gameObject.SetActive(completed && s < stars);
                }
            }

            // Color glowing SM_LevelPath segments (golden for completed links, cool blue-violet for locked ahead)
            for (int i = 0; i < pathSegments.Count; i++)
            {
                PathSegment seg = pathSegments[i];
                bool lit = seg.fromIndex < currentFrontierIndex || nodes[seg.fromIndex].completed;
                for (int r = 0; r < seg.renderers.Count; r++)
                {
                    var (mr, idx, isGlow) = seg.renderers[r];
                    if (!mr) continue;
                    var mats = mr.sharedMaterials;
                    if (idx >= 0 && idx < mats.Length)
                    {
                        mats[idx] = isGlow
                            ? (lit ? pathGoldMat : pathLockedMat)
                            : (lit ? trimGoldMat : trimLockedMat);
                        mr.sharedMaterials = mats;
                    }
                }
            }

            if (selectedIndex < 0 || selectedIndex >= NodeCount || !nodes[selectedIndex].unlocked)
                selectedIndex = currentFrontierIndex;
        }

        public void SelectIsland(int index, bool scrollToIt = true)
        {
            selectedIndex = Mathf.Clamp(index, 0, NodeCount - 1);
            if (scrollToIt) FocusIsland(selectedIndex, instant: false);
        }

        public void NudgeLockedIsland(int index)
        {
            if (index >= 0 && index < NodeCount)
                nodes[index].nudgeTimer = .32f;
        }

        public void FocusIsland(int index, bool instant)
        {
            int clamped = Mathf.Clamp(index, 0, NodeCount - 1);
            float desired = Mathf.Clamp(nodes[clamped].basePos.z - 2.6f, -1.2f, MaxScrollZ - 2.2f);
            targetScrollZ = desired;
            if (instant)
            {
                scrollZ = desired;
                scrollVelocity = 0f;
            }
        }

        public void SetScrollTarget(float z)
        {
            targetScrollZ = Mathf.Clamp(z, -1.6f, MaxScrollZ - 1.4f);
        }

        public void SetScrollInstant(float z)
        {
            float clamped = Mathf.Clamp(z, -1.6f, MaxScrollZ - 1.4f);
            scrollZ = targetScrollZ = clamped;
            scrollVelocity = 0f;
        }

        public void BeginDrag()
        {
            dragging = true;
            scrollVelocity = 0f;
        }

        public void DragByPixels(float deltaPixelsY, float screenHeight)
        {
            float unitsPerScreen = 13.5f;
            float deltaZ = -(deltaPixelsY / Mathf.Max(320f, screenHeight)) * unitsPerScreen;
            targetScrollZ = Mathf.Clamp(targetScrollZ + deltaZ, -1.6f, MaxScrollZ - 1.4f);
            scrollZ = Mathf.Lerp(scrollZ, targetScrollZ, .65f);
            scrollVelocity = deltaZ * 18f;
        }

        public void EndDrag()
        {
            dragging = false;
            targetScrollZ = Mathf.Clamp(targetScrollZ + scrollVelocity * .18f, -1.6f, MaxScrollZ - 1.4f);
        }

        public void Tick(float dt)
        {
            if (!visible) return;
            clock += dt;

            if (!dragging)
            {
                scrollZ = Mathf.SmoothDamp(scrollZ, targetScrollZ, ref scrollVelocity, .22f, 42f, dt);
            }

            for (int i = 0; i < NodeCount; i++)
            {
                IslandNode node = nodes[i];
                bool isCurrent = i == currentFrontierIndex;
                float bobAmp = isCurrent ? .11f : .065f;
                float bob = Mathf.Sin(clock * (isCurrent ? 2.4f : 1.55f) + node.bobPhase) * bobAmp;
                float shakeX = 0f;
                if (node.nudgeTimer > 0f)
                {
                    node.nudgeTimer = Mathf.Max(0f, node.nudgeTimer - dt);
                    shakeX = Mathf.Sin(node.nudgeTimer * 48f) * .16f * (node.nudgeTimer / .32f);
                }
                node.root.localPosition = node.basePos + new Vector3(shakeX, bob, 0f);

                if (isCurrent)
                {
                    float pulse = .5f + .5f * Mathf.Sin(clock * 4.4f);
                    if (node.islandVisual)
                        node.islandVisual.localScale = Vector3.one * (1f + .035f * pulse);
                    if (node.haloPool)
                    {
                        float hBase = node.isBoss ? 3.1f : 2.15f;
                        float hScale = hBase * Mathf.Lerp(.94f, 1.18f, pulse);
                        node.haloPool.localScale = new Vector3(hScale, hScale, 1f);
                    }
                }
                else
                {
                    if (node.islandVisual) node.islandVisual.localScale = Vector3.one;
                    if (node.completed)
                    {
                        for (int s = 0; s < 3; s++)
                        {
                            if (node.starModels[s] && node.starModels[s].gameObject.activeSelf)
                            {
                                float sway = Mathf.Sin(clock * 2.4f + s * 1.1f + i) * 10f;
                                node.starModels[s].localRotation = Quaternion.Euler(50f, sway, 0f);
                            }
                        }
                    }
                }
            }

            // Position Hero Knight proudly on the current frontier island's _Socket_Number
            if (knightMarker)
            {
                IslandNode cur = nodes[currentFrontierIndex];
                Vector3 sockWorld = cur.numberSocket ? cur.numberSocket.position : cur.root.position;
                Vector3 sockLocal = mapRoot.InverseTransformPoint(sockWorld);
                float kBob = Mathf.Sin(clock * 3.1f) * .04f;
                knightMarker.localPosition = sockLocal + new Vector3(0f, .02f + kBob, .08f);
                knightMarker.localRotation = Quaternion.Euler(0f, 118f + Mathf.Sin(clock * 1.1f) * 12f, 0f);
                if (knightShadow)
                    knightShadow.localPosition = sockLocal + new Vector3(.22f, .026f, -.08f);
            }

            // Position glowing selection halo around selected island
            if (selectionRing)
            {
                IslandNode sel = nodes[selectedIndex];
                float sp = .5f + .5f * Mathf.Sin(clock * 5.2f);
                float baseR = sel.isBoss ? 3.35f : 2.35f;
                float sr = baseR * Mathf.Lerp(.94f, 1.12f, sp);
                selectionRing.localPosition = sel.root.localPosition + new Vector3(0f, .05f, 0f);
                selectionRing.localScale = new Vector3(sr, sr, 1f);
            }
        }

        public void GetCameraPose(out Vector3 position, out Quaternion rotation, out float fov)
        {
            float swayX = Mathf.Sin(scrollZ * .15f) * .28f;
            Vector3 focus = new Vector3(swayX, .05f, scrollZ + 4.15f);
            position = new Vector3(swayX * .38f, 11.6f, scrollZ - 7.4f);
            rotation = Quaternion.LookRotation((focus - position).normalized, Vector3.up);
            fov = 39f;
        }

        public bool TryPickIsland(Camera cam, Vector2 screenPos, out int levelIndex)
        {
            levelIndex = -1;
            if (!visible || !cam) return false;
            float maxDistPx = 50f * (Screen.width / 390f);
            float bestDist = maxDistPx;
            for (int i = 0; i < NodeCount; i++)
            {
                Vector3 wp = nodes[i].numberSocket ? nodes[i].numberSocket.position : nodes[i].root.position;
                Vector3 sp = cam.WorldToScreenPoint(wp);
                if (sp.z <= 0.5f) continue;
                float d = Vector2.Distance(new Vector2(sp.x, sp.y), screenPos);
                if (d < bestDist)
                {
                    bestDist = d;
                    levelIndex = i;
                }
            }
            return levelIndex >= 0;
        }

        public void ProjectNodesToScreen(Camera cam, Vector2[] outScreenPos, bool[] outVisible)
        {
            if (!visible || !cam)
            {
                for (int i = 0; i < outVisible.Length; i++) outVisible[i] = false;
                return;
            }
            int count = Mathf.Min(NodeCount, Mathf.Min(outScreenPos.Length, outVisible.Length));
            for (int i = 0; i < count; i++)
            {
                // Project directly onto Blender *_Socket_Number (ivory center plate)!
                Vector3 wp = nodes[i].numberSocket ? nodes[i].numberSocket.position : nodes[i].root.position;
                if (i == currentFrontierIndex) wp += new Vector3(0f, .05f, -.52f); // Keep frontier number crisp in front of Hero Knight!
                Vector3 sp = cam.WorldToScreenPoint(wp);
                bool onScreen = sp.z > 1.0f && sp.z < 38f
                    && sp.x > -40f && sp.x < Screen.width + 40f
                    && sp.y > Screen.height * .16f && sp.y < Screen.height * .85f;
                outVisible[i] = onScreen;
                outScreenPos[i] = new Vector2(sp.x, sp.y);
            }
        }

        static Vector3 ComputeNodePosition(int index)
        {
            float z = index * StepZ;
            // Boss Level 20 sits centered & proud at the crest of Chapter 1!
            float x = index == NodeCount - 1 ? 0f : Mathf.Sin(index * .88f) * 1.48f;
            float y = Mathf.Sin(index * .62f) * .22f;
            return new Vector3(x, y, z);
        }

        Material MakeIslandMat(string name, Shader sh, Color baseCol, Color shadowCol, Color rimCol,
            Color horizonCol, Vector4 sunDir, float rimStrength, float haze)
        {
            var mat = new Material(sh) { name = name, enableInstancing = true };
            mat.SetColor(ColorProp, baseCol);
            mat.SetColor(IslandShadowProp, shadowCol);
            mat.SetColor(IslandRimProp, rimCol);
            mat.SetColor(IslandHorizonProp, horizonCol);
            mat.SetFloat(RimStrengthProp, rimStrength);
            mat.SetFloat(IslandHazeProp, haze);
            mat.SetVector(IslandSunDirProp, sunDir);
            owned.Add(mat);
            return mat;
        }

        Material MakeSurfaceMat(string name, Shader sh, Color col, float shadeMin, Color emission,
            Color rim, float rimPower, float rimStrength, float metallic, float smoothness)
        {
            var mat = new Material(sh) { name = name, enableInstancing = true };
            mat.SetColor(ColorProp, col);
            mat.SetFloat(ShadeMinProp, shadeMin);
            mat.SetColor(EmissionProp, emission);
            mat.SetColor(RimColorProp, rim);
            mat.SetFloat(RimPowerProp, rimPower);
            mat.SetFloat(RimStrengthProp, rimStrength);
            mat.SetFloat(MetallicProp, metallic);
            mat.SetFloat(SmoothnessProp, smoothness);
            owned.Add(mat);
            return mat;
        }

        Material MakePoolMat(string name, Shader sh, Color col, float alpha, float falloff)
        {
            var mat = new Material(sh) { name = name, enableInstancing = true };
            mat.SetColor(ColorProp, new Color(col.r, col.g, col.b, alpha));
            mat.SetFloat(FalloffProp, falloff);
            owned.Add(mat);
            return mat;
        }

        static Color ScaleHdr(Color c, float intensity) => new Color(c.r * intensity, c.g * intensity, c.b * intensity, 1f);

        static void ConfigureRenderer(MeshRenderer r)
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }

        static Mesh BuildQuadMesh()
        {
            var m = new Mesh { name = "MapQuad" };
            m.vertices = new[]
            {
                new Vector3(-.5f, -.5f, 0f), new Vector3(.5f, -.5f, 0f),
                new Vector3(.5f, .5f, 0f),   new Vector3(-.5f, .5f, 0f)
            };
            m.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateNormals();
            return m;
        }

        public void Dispose()
        {
            if (mapRoot) Object.Destroy(mapRoot.gameObject);
            foreach (var asset in owned)
                if (asset) Object.Destroy(asset);
        }
    }
}
