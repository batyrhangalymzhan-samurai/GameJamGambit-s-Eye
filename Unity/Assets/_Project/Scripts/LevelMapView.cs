using System;
using System.Collections.Generic;
using Horse.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Horse.Gameplay
{
    /// <summary>
    /// 3D Floating-Island Level Map for Chapter 1 (20 levels ascending through the Dream sky).
    /// Completed islands gleam in 24k gold with orbiting 3D star gems; the current frontier island
    /// pulses with a golden halo and hosts the 3D Hero Knight; locked islands shimmer softly in cobalt dusk.
    /// All 20 islands are connected by an illuminated Catmull-Rom stepping-stone path with smooth inertial scrolling.
    /// </summary>
    internal sealed class LevelMapView : IDisposable
    {
        const int NodeCount = 20;
        const float StepZ = 3.15f;
        const float MaxScrollZ = (NodeCount - 1) * StepZ;
        const int PathBeadsPerSegment = 6;

        static readonly int ColorProp = Shader.PropertyToID("_Color");
        static readonly int EmissionProp = Shader.PropertyToID("_EmissionColor");
        static readonly int RimColorProp = Shader.PropertyToID("_RimColor");
        static readonly int RimStrengthProp = Shader.PropertyToID("_RimStrength");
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

        sealed class IslandNode
        {
            public Transform root;
            public Transform islandVisual;
            public Transform plinth;
            public Transform haloPool;
            public Transform[] starGems = new Transform[3];
            public MeshRenderer[] starRenderers = new MeshRenderer[3];
            public MeshRenderer plinthRenderer;
            public MeshRenderer haloRenderer;
            public readonly List<(MeshRenderer renderer, int matIndex, bool isTop)> islandRenderers = new List<(MeshRenderer, int, bool)>(4);
            public Vector3 basePos;
            public float bobPhase;
            public bool completed;
            public bool unlocked;
            public int stars;
            public float nudgeTimer;
        }

        sealed class PathBead
        {
            public Transform transform;
            public MeshRenderer renderer;
            public int fromIndex;
            public float tInSegment;
            public Vector3 basePos;
        }

        readonly Transform mapRoot;
        readonly IslandNode[] nodes = new IslandNode[NodeCount];
        readonly List<PathBead> pathBeads = new List<PathBead>(NodeCount * PathBeadsPerSegment);
        readonly List<Object> owned = new List<Object>();
        readonly Transform knightMarker;
        readonly Transform selectionRing;
        readonly MeshRenderer selectionRingRenderer;

        // Reusable shared materials (zero per-frame allocations)
        readonly Material goldIslandTopMat, goldIslandRockMat;
        readonly Material currentIslandTopMat, currentIslandRockMat;
        readonly Material lockedIslandTopMat, lockedIslandRockMat;
        readonly Material plinthGoldMat, plinthCurrentMat, plinthLockedMat;
        readonly Material starLitMat, starDimMat;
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

            // Island materials: Completed (golden), Current (radiant champagne-gold), Locked (misty cobalt)
            goldIslandTopMat = MakeIslandMat("MapIsland_GoldTop", islandShader,
                new Color32(255, 202, 74, 255), new Color32(142, 92, 24, 255), new Color32(255, 236, 152, 255), horizonCol, sunDir, .85f, .18f);
            goldIslandRockMat = MakeIslandMat("MapIsland_GoldRock", islandShader,
                new Color32(84, 92, 148, 255), new Color32(28, 38, 86, 255), new Color32(255, 212, 110, 255), horizonCol, sunDir, .72f, .22f);

            currentIslandTopMat = MakeIslandMat("MapIsland_CurrentTop", islandShader,
                new Color32(255, 228, 136, 255), new Color32(158, 118, 48, 255), new Color32(255, 248, 204, 255), horizonCol, sunDir, 1.05f, .12f);
            currentIslandRockMat = MakeIslandMat("MapIsland_CurrentRock", islandShader,
                new Color32(58, 84, 162, 255), new Color32(20, 36, 92, 255), new Color32(255, 224, 138, 255), horizonCol, sunDir, .85f, .16f);

            lockedIslandTopMat = MakeIslandMat("MapIsland_LockedTop", islandShader,
                new Color32(68, 88, 148, 255), new Color32(26, 40, 92, 255), new Color32(142, 174, 240, 255), horizonCol, sunDir, .38f, .34f);
            lockedIslandRockMat = MakeIslandMat("MapIsland_LockedRock", islandShader,
                new Color32(26, 42, 96, 255), new Color32(10, 20, 58, 255), new Color32(118, 148, 220, 255), horizonCol, sunDir, .30f, .38f);

            // Plinth, star, and glowing path materials
            plinthGoldMat = MakeSurfaceMat("MapPlinth_Gold", surfaceShader,
                new Color32(255, 186, 44, 255), .42f, ScaleHdr(new Color32(255, 168, 32, 255), .28f),
                new Color32(255, 242, 186, 255), 2.8f, .58f, .88f, .88f);
            plinthCurrentMat = MakeSurfaceMat("MapPlinth_Current", surfaceShader,
                new Color32(255, 244, 212, 255), .58f, ScaleHdr(new Color32(255, 222, 118, 255), .92f),
                new Color32(255, 252, 232, 255), 2.4f, .85f, .35f, .92f);
            plinthLockedMat = MakeSurfaceMat("MapPlinth_Locked", surfaceShader,
                new Color32(24, 34, 72, 255), .32f, Color.black,
                new Color32(108, 142, 224, 255), 3.0f, .35f, .15f, .62f);

            Color starGold = new Color32(255, 204, 56, 255);
            starLitMat = MakeSurfaceMat("MapStar_Lit", surfaceShader,
                starGold, .65f, ScaleHdr(starGold, 1.55f),
                new Color32(255, 248, 204, 255), 2.2f, .60f, .90f, .92f);
            starDimMat = MakeSurfaceMat("MapStar_Dim", surfaceShader,
                new Color32(34, 48, 92, 255), .35f, Color.black,
                new Color32(92, 118, 178, 255), 3.0f, .25f, .25f, .55f);

            Color pathGold = new Color32(255, 214, 92, 255);
            pathGoldMat = MakeSurfaceMat("MapPath_Gold", surfaceShader,
                pathGold, .82f, ScaleHdr(pathGold, 1.45f),
                new Color32(255, 248, 204, 255), 2.4f, .55f, .65f, .86f);
            Color pathBlue = new Color32(94, 134, 222, 255);
            pathLockedMat = MakeSurfaceMat("MapPath_Locked", surfaceShader,
                pathBlue, .55f, ScaleHdr(pathBlue, .35f),
                new Color32(162, 192, 255, 255), 2.8f, .35f, .10f, .68f);

            haloGoldMat = MakePoolMat("MapHalo_Gold", poolShader, new Color32(255, 212, 92, 255), .58f, 2.25f);
            selectionPoolMat = MakePoolMat("MapHalo_Select", poolShader, new Color32(255, 244, 186, 255), .74f, 1.95f);

            // Meshes (reuse Blender SM_Island_01..03, SM_Tile_Soft, SM_Knight + procedural diamond star & path pearl)
            GameObject[] islandPrefabs = bgTheme != null ? bgTheme.islandModels : null;
            Mesh softTileMesh = ExtractMesh(dreamTheme ? dreamTheme.softTileModel : null);
            Mesh starMesh = BuildStarGemMesh();
            Mesh beadMesh = BuildDiamondBeadMesh();
            Mesh quadMesh = BuildQuadMesh();
            owned.Add(starMesh);
            owned.Add(beadMesh);
            owned.Add(quadMesh);

            // Build the 20 Chapter 1 floating island nodes along a winding ascending dream path
            for (int i = 0; i < NodeCount; i++)
            {
                Vector3 pos = ComputeNodePosition(i);
                var nodeGo = new GameObject($"MapLevel_{i + 1:D2}");
                var nodeRoot = nodeGo.transform;
                nodeRoot.SetParent(mapRoot, false);
                nodeRoot.localPosition = pos;

                var node = new IslandNode
                {
                    root = nodeRoot,
                    basePos = pos,
                    bobPhase = i * 0.85f
                };

                // Sculpted 3D floating garden island from Blender SM_Island_01..03
                GameObject prefab = (islandPrefabs != null && islandPrefabs.Length > 0)
                    ? islandPrefabs[i % islandPrefabs.Length]
                    : null;
                if (prefab)
                {
                    var inst = Object.Instantiate(prefab, nodeRoot);
                    inst.name = "IslandBody";
                    var it = inst.transform;
                    it.localPosition = new Vector3(0f, -.42f, 0f);
                    float yaw = (i % 2 == 0 ? 18f : -22f) + Mathf.Sin(i * 1.7f) * 14f;
                    it.localRotation = Quaternion.Euler(10f, yaw, 0f);
                    it.localScale = Vector3.one * (i == NodeCount - 1 ? .29f : .24f);
                    node.islandVisual = it;

                    foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        ConfigureRenderer(r);
                        var mats = r.sharedMaterials;
                        for (int m = 0; m < mats.Length; m++)
                        {
                            string mn = mats[m] ? mats[m].name : "";
                            bool isTop = mn.IndexOf("Top", StringComparison.OrdinalIgnoreCase) >= 0;
                            node.islandRenderers.Add((r, m, isTop));
                        }
                    }
                }

                // Chess plinth (SM_Tile_Soft) resting atop the island terrace
                var plinthGo = new GameObject("Plinth");
                var pt = plinthGo.transform;
                pt.SetParent(nodeRoot, false);
                pt.localPosition = new Vector3(0f, .10f, 0f);
                pt.localScale = new Vector3(i == NodeCount - 1 ? 1.02f : .84f, .62f, i == NodeCount - 1 ? 1.02f : .84f);
                plinthGo.AddComponent<MeshFilter>().sharedMesh = softTileMesh ? softTileMesh : beadMesh;
                node.plinthRenderer = plinthGo.AddComponent<MeshRenderer>();
                ConfigureRenderer(node.plinthRenderer);
                node.plinthRenderer.sharedMaterial = plinthLockedMat;
                node.plinth = pt;

                // Soft glowing aura halo pool beneath/around plinth (active on completed & pulsing on current)
                var haloGo = new GameObject("Halo");
                var ht = haloGo.transform;
                ht.SetParent(nodeRoot, false);
                ht.localPosition = new Vector3(0f, .31f, 0f);
                ht.localRotation = Quaternion.Euler(90f, 0f, 0f);
                ht.localScale = new Vector3(1.95f, 1.95f, 1f);
                haloGo.AddComponent<MeshFilter>().sharedMesh = quadMesh;
                node.haloRenderer = haloGo.AddComponent<MeshRenderer>();
                ConfigureRenderer(node.haloRenderer);
                node.haloRenderer.sharedMaterial = haloGoldMat;
                node.haloPool = ht;

                // 3 miniature 3D star gems hovering in an arc over the island (visible when completed)
                for (int s = 0; s < 3; s++)
                {
                    var sGo = new GameObject($"Star_{s}");
                    var st = sGo.transform;
                    st.SetParent(nodeRoot, false);
                    float sx = (s - 1) * .42f;
                    float sy = .96f + (s == 1 ? .16f : 0f);
                    st.localPosition = new Vector3(sx, sy, .10f);
                    st.localScale = Vector3.one * (s == 1 ? .30f : .24f);
                    sGo.AddComponent<MeshFilter>().sharedMesh = starMesh;
                    var sr = sGo.AddComponent<MeshRenderer>();
                    ConfigureRenderer(sr);
                    sr.sharedMaterial = starDimMat;
                    sGo.SetActive(false);
                    node.starGems[s] = st;
                    node.starRenderers[s] = sr;
                }

                nodes[i] = node;
            }

            // Glowing stepping-stone spline path connecting island i -> i+1
            for (int i = 0; i < NodeCount - 1; i++)
            {
                Vector3 p0 = nodes[Mathf.Max(0, i - 1)].basePos;
                Vector3 p1 = nodes[i].basePos;
                Vector3 p2 = nodes[i + 1].basePos;
                Vector3 p3 = nodes[Mathf.Min(NodeCount - 1, i + 2)].basePos;

                for (int k = 1; k <= PathBeadsPerSegment; k++)
                {
                    float t = k / (float)(PathBeadsPerSegment + 1);
                    Vector3 bp = CatmullRom(p0, p1, p2, p3, t);
                    bp.y += .22f + Mathf.Sin(Mathf.PI * t) * .16f;

                    var beadGo = new GameObject($"PathBead_{i}_{k}");
                    var bt = beadGo.transform;
                    bt.SetParent(mapRoot, false);
                    bt.localPosition = bp;
                    float midScale = Mathf.Lerp(.16f, .24f, Mathf.Sin(Mathf.PI * t));
                    bt.localScale = new Vector3(midScale, midScale * .45f, midScale * 1.45f);

                    Vector3 nextP = CatmullRom(p0, p1, p2, p3, Mathf.Min(1f, t + .04f));
                    Vector3 dir = nextP - bp;
                    dir.y = 0f;
                    if (dir.sqrMagnitude > .0001f)
                        bt.localRotation = Quaternion.LookRotation(dir.normalized, Vector3.up);

                    beadGo.AddComponent<MeshFilter>().sharedMesh = beadMesh;
                    var br = beadGo.AddComponent<MeshRenderer>();
                    ConfigureRenderer(br);
                    br.sharedMaterial = pathLockedMat;

                    pathBeads.Add(new PathBead
                    {
                        transform = bt,
                        renderer = br,
                        fromIndex = i,
                        tInSegment = t,
                        basePos = bp
                    });
                }
            }

            // Selection glow ring that highlights whichever island the player tapped
            var selGo = new GameObject("SelectionRing");
            selectionRing = selGo.transform;
            selectionRing.SetParent(mapRoot, false);
            selectionRing.localRotation = Quaternion.Euler(90f, 0f, 0f);
            selectionRing.localScale = new Vector3(2.55f, 2.55f, 1f);
            selGo.AddComponent<MeshFilter>().sharedMesh = quadMesh;
            selectionRingRenderer = selGo.AddComponent<MeshRenderer>();
            ConfigureRenderer(selectionRingRenderer);
            selectionRingRenderer.sharedMaterial = selectionPoolMat;

            // 3D Hero Knight marker standing atop the current frontier island
            if (dreamTheme && dreamTheme.horseModel)
            {
                var kInst = Object.Instantiate(dreamTheme.horseModel, mapRoot);
                kInst.name = "MapKnightMarker";
                knightMarker = kInst.transform;
                knightMarker.localScale = Vector3.one * .92f;
                knightMarker.localRotation = Quaternion.Euler(0f, -125f, 0f);
                var bodyMat = MakeSurfaceMat("MapKnight_Body", surfaceShader,
                    dreamTheme.knightBodyColor.a > 0 ? dreamTheme.knightBodyColor : new Color32(248, 241, 226, 255),
                    .28f, Color.black, ScaleHdr(new Color32(255, 226, 148, 255), 1.15f), 3.4f, .60f, 0f, .88f);
                var goldMat = MakeSurfaceMat("MapKnight_Gold", surfaceShader,
                    dreamTheme.knightAccentColor.a > 0 ? dreamTheme.knightAccentColor : new Color32(255, 188, 56, 255),
                    .42f, ScaleHdr(new Color32(255, 188, 56, 255), .08f),
                    ScaleHdr(new Color(1f, .78f, .34f, 1f), 1.15f), 3.0f, .52f, .86f, .84f);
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
            }

            SetVisible(false);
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

                Material topMat = isCurrent ? currentIslandTopMat : completed ? goldIslandTopMat : lockedIslandTopMat;
                Material rockMat = isCurrent ? currentIslandRockMat : completed ? goldIslandRockMat : lockedIslandRockMat;
                for (int r = 0; r < node.islandRenderers.Count; r++)
                {
                    var (mr, idx, isTop) = node.islandRenderers[r];
                    if (!mr) continue;
                    var mats = mr.sharedMaterials;
                    if (idx >= 0 && idx < mats.Length)
                    {
                        mats[idx] = isTop ? topMat : rockMat;
                        mr.sharedMaterials = mats;
                    }
                }

                if (node.plinthRenderer)
                {
                    node.plinthRenderer.sharedMaterial = isCurrent ? plinthCurrentMat : completed ? plinthGoldMat : plinthLockedMat;
                    node.plinthRenderer.SetPropertyBlock(null);
                }

                if (node.haloPool)
                    node.haloPool.gameObject.SetActive(completed || isCurrent);

                for (int s = 0; s < 3; s++)
                {
                    if (node.starGems[s]) node.starGems[s].gameObject.SetActive(completed);
                    if (node.starRenderers[s]) node.starRenderers[s].sharedMaterial = s < stars ? starLitMat : starDimMat;
                }
            }

            for (int i = 0; i < pathBeads.Count; i++)
            {
                PathBead bead = pathBeads[i];
                bool lit = bead.fromIndex < currentFrontierIndex || nodes[bead.fromIndex].completed;
                if (bead.renderer)
                {
                    bead.renderer.sharedMaterial = lit ? pathGoldMat : pathLockedMat;
                    bead.renderer.SetPropertyBlock(null);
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
                float bobAmp = isCurrent ? .12f : .075f;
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
                    float plinthScale = (.84f + (i == NodeCount - 1 ? .18f : 0f)) * (1f + .065f * pulse);
                    node.plinth.localScale = new Vector3(plinthScale, .62f * (1f + .05f * pulse), plinthScale);
                    if (node.haloPool)
                    {
                        float hScale = Mathf.Lerp(1.85f, 2.55f, pulse);
                        node.haloPool.localScale = new Vector3(hScale, hScale, 1f);
                    }
                    if (node.plinthRenderer)
                    {
                        Color glow = ScaleHdr(new Color32(255, 224, 118, 255), Mathf.Lerp(.65f, 1.45f, pulse));
                        pulseBlock.SetColor(EmissionProp, glow);
                        node.plinthRenderer.SetPropertyBlock(pulseBlock);
                    }
                }
                else if (node.completed)
                {
                    float spin = clock * 58f + i * 24f;
                    for (int s = 0; s < 3; s++)
                    {
                        if (node.starGems[s])
                        {
                            float starBob = Mathf.Sin(clock * 2.6f + s * 1.1f + i) * .04f;
                            float sx = (s - 1) * .42f;
                            float sy = .98f + (s == 1 ? .16f : 0f) + starBob;
                            node.starGems[s].localPosition = new Vector3(sx, sy, .10f);
                            node.starGems[s].localRotation = Quaternion.Euler(28f, spin + s * 35f, 0f);
                        }
                    }
                }
            }

            // Position Hero Knight marker gently breathing on top of the current frontier island
            if (knightMarker)
            {
                IslandNode cur = nodes[currentFrontierIndex];
                float kBob = Mathf.Sin(clock * 3.1f) * .045f;
                knightMarker.localPosition = cur.root.localPosition + new Vector3(0f, .29f + kBob, 0f);
                knightMarker.localRotation = Quaternion.Euler(0f, -125f + Mathf.Sin(clock * 1.1f) * 14f, 0f);
            }

            // Position glowing selection halo around selected island
            if (selectionRing)
            {
                IslandNode sel = nodes[selectedIndex];
                float sp = .5f + .5f * Mathf.Sin(clock * 5.2f);
                float sr = Mathf.Lerp(2.25f, 2.68f, sp);
                selectionRing.localPosition = sel.root.localPosition + new Vector3(0f, .32f, 0f);
                selectionRing.localScale = new Vector3(sr, sr, 1f);
            }

            // Animate traveling golden pulse wave flowing along completed path beads toward the current island
            float wavePos = Mathf.Repeat(clock * 2.4f, Mathf.Max(1f, currentFrontierIndex + 1.5f));
            for (int i = 0; i < pathBeads.Count; i++)
            {
                PathBead b = pathBeads[i];
                bool isLit = b.fromIndex < currentFrontierIndex || nodes[b.fromIndex].completed;
                float beadWave = Mathf.Sin(clock * 2.2f + i * .55f) * .04f;
                b.transform.localPosition = b.basePos + new Vector3(0f, beadWave, 0f);
                if (isLit && b.renderer)
                {
                    float segPos = b.fromIndex + b.tInSegment;
                    float dist = Mathf.Abs(segPos - wavePos);
                    float glowBoost = Mathf.Exp(-dist * dist * 4.5f);
                    float sMul = 1f + glowBoost * .35f;
                    float baseW = Mathf.Lerp(.16f, .24f, Mathf.Sin(Mathf.PI * b.tInSegment));
                    b.transform.localScale = new Vector3(baseW * sMul, baseW * .45f * sMul, baseW * 1.45f * sMul);
                }
            }
        }

        public void GetCameraPose(out Vector3 position, out Quaternion rotation, out float fov)
        {
            float swayX = Mathf.Sin(scrollZ * .16f) * .30f;
            Vector3 focus = new Vector3(swayX, .20f, scrollZ + 4.15f);
            position = new Vector3(swayX * .38f, 11.8f, scrollZ - 7.6f);
            rotation = Quaternion.LookRotation((focus - position).normalized, Vector3.up);
            fov = 39f;
        }

        public bool TryPickIsland(Camera cam, Vector2 screenPos, out int levelIndex)
        {
            levelIndex = -1;
            if (!visible || !cam) return false;
            float maxDistPx = 46f * (Screen.width / 390f);
            float bestDist = maxDistPx;
            for (int i = 0; i < NodeCount; i++)
            {
                Vector3 wp = nodes[i].root.position + new Vector3(0f, .22f, 0f);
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
                Vector3 wp = nodes[i].root.position + new Vector3(0f, -.25f, -.55f);
                Vector3 sp = cam.WorldToScreenPoint(wp);
                bool onScreen = sp.z > 1.0f && sp.z < 36f
                    && sp.x > -40f && sp.x < Screen.width + 40f
                    && sp.y > Screen.height * .16f && sp.y < Screen.height * .84f;
                outVisible[i] = onScreen;
                outScreenPos[i] = new Vector2(sp.x, sp.y);
            }
        }

        static Vector3 ComputeNodePosition(int index)
        {
            float z = index * StepZ;
            float x = Mathf.Sin(index * .84f) * 1.48f;
            float y = Mathf.Sin(index * .62f) * .26f;
            return new Vector3(x, y, z);
        }

        static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * (
                (2f * p1) +
                (-p0 + p2) * t +
                (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        static Mesh ExtractMesh(GameObject prefab)
        {
            if (!prefab) return null;
            var mf = prefab.GetComponentInChildren<MeshFilter>(true);
            return mf ? mf.sharedMesh : null;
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

        // Sculpted 5-point beveled star gem mesh (zero external dependency, gleams nicely with Bloom)
        static Mesh BuildStarGemMesh()
        {
            var verts = new List<Vector3>(48);
            var norms = new List<Vector3>(48);
            var tris = new List<int>(90);
            const int points = 5;
            const float rOuter = .52f, rInner = .23f, halfDepth = .16f;
            Vector3 front = new Vector3(0f, 0f, halfDepth);
            Vector3 back = new Vector3(0f, 0f, -halfDepth);

            var rim = new Vector3[points * 2];
            for (int i = 0; i < points * 2; i++)
            {
                float ang = (i * Mathf.PI / points) + Mathf.PI * .5f;
                float r = (i & 1) == 0 ? rOuter : rInner;
                rim[i] = new Vector3(Mathf.Cos(ang) * r, Mathf.Sin(ang) * r, 0f);
            }
            for (int i = 0; i < rim.Length; i++)
            {
                Vector3 a = rim[i];
                Vector3 b = rim[(i + 1) % rim.Length];
                AddTri(verts, norms, tris, front, b, a);
                AddTri(verts, norms, tris, back, a, b);
            }
            var m = new Mesh { name = "MapStarGem" };
            m.SetVertices(verts);
            m.SetNormals(norms);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildDiamondBeadMesh()
        {
            var verts = new List<Vector3>(24);
            var norms = new List<Vector3>(24);
            var tris = new List<int>(24);
            Vector3 top = new Vector3(0f, .5f, 0f);
            Vector3 bot = new Vector3(0f, -.5f, 0f);
            Vector3[] ring =
            {
                new Vector3(0f, 0f, .5f),
                new Vector3(.5f, 0f, 0f),
                new Vector3(0f, 0f, -.5f),
                new Vector3(-.5f, 0f, 0f)
            };
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = ring[i];
                Vector3 b = ring[(i + 1) % 4];
                AddTri(verts, norms, tris, top, a, b);
                AddTri(verts, norms, tris, bot, b, a);
            }
            var m = new Mesh { name = "MapPathBead" };
            m.SetVertices(verts);
            m.SetNormals(norms);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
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

        static void AddTri(List<Vector3> verts, List<Vector3> norms, List<int> tris, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            int idx = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            norms.Add(n); norms.Add(n); norms.Add(n);
            tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
        }

        public void Dispose()
        {
            if (mapRoot) Object.Destroy(mapRoot.gameObject);
            foreach (var asset in owned)
                if (asset) Object.Destroy(asset);
        }
    }
}
