using System;
using System.Collections.Generic;
using Horse.Core;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Horse.Gameplay
{
    // Every strip, tile, wall, torch, mimic and hint lives for the lifetime of the scene (zero runtime GC).
    internal sealed class RibbonView
    {
        const int RowCount = 24;
        const float TileYOffset = -.3f;
        const float WallHalfOffset = .78f;
        const float MarkFadeSeconds = .24f;
        const float CaptureFlashSeconds = .16f;
        const float MimicOpenHoldTime = .155f; // Frame ~9.3 of 24 @ 60fps: jaws wide open, eyes visible

        sealed class MimicSlot
        {
            public readonly Transform root;
            public readonly Transform jawFar;
            public readonly PlayableGraph graph;
            public readonly AnimationClipPlayable clipPlayable;
            public readonly float clipLength;
            public bool active;
            public Cell cell;
            public bool holdingOpen;
            public bool closingDown;
            public bool playingBite;
            public bool loggedPeak;
            public float animTime;
            public float breathClock;

            public MimicSlot(Transform parent, GameObject prefab, AnimationClip clip, Action<Transform> applyMaterials, int index)
            {
                var inst = Object.Instantiate(prefab, parent);
                inst.name = $"SM_Tile_Mimic_{index}";
                root = inst.transform;
                root.localRotation = Quaternion.identity;
                applyMaterials(root);
                jawFar = FindChildRecursive(root, "SM_Tile_Mimic_JawFar");

                var animator = inst.GetComponent<Animator>();
                if (!animator) animator = inst.AddComponent<Animator>();
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                clipLength = clip ? clip.length : .4f;
                if (clip)
                {
                    graph = PlayableGraph.Create($"MimicBite_{index}");
                    graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                    var output = AnimationPlayableOutput.Create(graph, "MimicOut", animator);
                    clipPlayable = AnimationClipPlayable.Create(graph, clip);
                    clipPlayable.SetApplyFootIK(false);
                    clipPlayable.SetApplyPlayableIK(false);
                    output.SetSourcePlayable(clipPlayable);
                    graph.Play();
                    Evaluate(0f);
                }
                root.gameObject.SetActive(false);
            }

            public void PlaceOpenAndHold(Cell targetCell, float centerColumn)
            {
                cell = targetCell;
                active = true;
                holdingOpen = true;
                closingDown = false;
                playingBite = false;
                loggedPeak = false;
                animTime = 0f;
                breathClock = 0f;
                root.localPosition = new Vector3(targetCell.Col - centerColumn, TileYOffset, targetCell.Row);
                root.gameObject.SetActive(true);
                Evaluate(0f);
            }

            public void PlayFullBite(Cell targetCell, float centerColumn)
            {
                cell = targetCell;
                active = true;
                holdingOpen = false;
                closingDown = false;
                playingBite = true;
                loggedPeak = false;
                animTime = 0f;
                root.localPosition = new Vector3(targetCell.Col - centerColumn, TileYOffset, targetCell.Row);
                root.gameObject.SetActive(true);
                Evaluate(0f);
            }

            public void TriggerBiteFromCurrent()
            {
                holdingOpen = false;
                closingDown = false;
                playingBite = true;
                animTime = Mathf.Clamp(animTime, 0f, MimicOpenHoldTime);
            }

            public void BeginClose()
            {
                if (!active || !holdingOpen) return;
                holdingOpen = false;
                closingDown = true;
            }

            public void Hide()
            {
                active = false;
                holdingOpen = false;
                closingDown = false;
                playingBite = false;
                animTime = 0f;
                root.gameObject.SetActive(false);
            }

            public void Tick(float dt)
            {
                if (!active) return;
                if (holdingOpen)
                {
                    if (animTime < MimicOpenHoldTime)
                    {
                        animTime = Mathf.Min(MimicOpenHoldTime, animTime + dt);
                        Evaluate(animTime);
                    }
                    else
                    {
                        breathClock += dt;
                        float breath = MimicOpenHoldTime - .007f + .009f * Mathf.Sin(breathClock * 4.5f);
                        Evaluate(Mathf.Clamp(breath, .11f, .165f));
                    }
#if DEVELOPMENT_BUILD
                    if (!loggedPeak && animTime >= .14f)
                    {
                        loggedPeak = true;
                        LogMimicState("open_peak", this);
                    }
#endif
                }
                else if (closingDown)
                {
                    animTime = Mathf.Max(0f, animTime - dt * 1.4f);
                    Evaluate(animTime);
                    if (animTime <= 0f) closingDown = false;
                }
                else if (playingBite)
                {
                    animTime += dt;
                    if (animTime >= clipLength)
                    {
                        animTime = clipLength;
                        playingBite = false;
                    }
                    Evaluate(animTime);
#if DEVELOPMENT_BUILD
                    if (!loggedPeak && animTime >= .12f)
                    {
                        loggedPeak = true;
                        LogMimicState("bite_peak", this);
                    }
#endif
                }
            }

            void Evaluate(float timeSec)
            {
                if (!graph.IsValid()) return;
                clipPlayable.SetTime(timeSec);
                graph.Evaluate(0f);
            }

            public void Dispose()
            {
                if (graph.IsValid()) graph.Destroy();
            }
        }

        readonly Transform[] rows = new Transform[RowCount];
        readonly MeshRenderer[] fallbackRowRenderers = new MeshRenderer[RowCount];
        readonly int[] rowIndices = new int[RowCount];

        // Per-cell floor & rune pools (art models)
        readonly Transform[,] floorCells;
        readonly MeshFilter[,] floorFilters;
        readonly MeshRenderer[,] floorRenderers;
        readonly Transform[,] runeCells;
        readonly Transform[,] runeGlyphs;
        readonly MeshRenderer[,] runeGlyphRenderers;

        // Intact floor tile (SM_Tile_Floor_00, ~70%) + cracked floor variants (SM_Tile_Floor_01..03, ~30%)
        readonly Mesh intactFloorMesh;
        readonly Material[] intactFloorMaterials;
        readonly Mesh[] floorVariantMeshes;
        readonly Material[][] floorVariantMaterials;
        readonly bool useArtFloor, useArtRune, useArtMimic, useArtKnight;

        // 3D Knight landing squash animation (A_Knight_Land on child SM_Knight_Body)
        readonly Transform knightBody;
        readonly PlayableGraph knightGraph;
        readonly AnimationClipPlayable knightLandPlayable;
        readonly float knightLandLength;
        bool knightLanding;
        float knightLandTime;
#if DEVELOPMENT_BUILD
        bool knightLandLogged;
#endif

        // Legacy procedural mark fallback (only used if runeTileModel is absent)
        readonly Transform[,] marks;
        readonly MeshRenderer[,] markGoldRenderers;

        readonly bool[,] markExists;
        readonly bool[,] markConsumed;
        readonly bool[,] markInWindow;
        readonly bool[,] markHiddenByMimic;
        readonly float[,] markReveal;

        // Torch flames for subtle atmospheric flicker
        readonly List<Transform> torchFlames = new List<Transform>(16);

        // Legal-move highlight frames (perimeter bars so 3D tile cracks & raised runes stay visible)
        readonly Transform[] hints = new Transform[JumpDirs.Count];
        readonly MeshRenderer[][] hintMintRenderers = new MeshRenderer[JumpDirs.Count][];
        readonly Transform[] fallbackBadges = new Transform[JumpDirs.Count];
        readonly Transform[] closedEyes = new Transform[2];

        // Fork mark cells tracked for strictly identical synchronized pulsation
        readonly Cell[] forkMarkCells = new Cell[JumpDirs.Count];
        int forkMarkCount;

        // Pooled 3D Mimics (2 slots: e.g. tutorial open mimic + next reveal)
        readonly MimicSlot[] mimicSlots = new MimicSlot[2];
        int nextMimicSlot;

        // Procedural fallback mimic jaws (only used if mimicTileModel is absent)
        readonly Transform[] fallbackJaws = new Transform[2];
        readonly Transform fallbackMimicTile;

        readonly Transform actor, belt, captureFlash;
        readonly MeshRenderer captureFlashRenderer;
        readonly List<Object> owned = new List<Object>();
        readonly Dictionary<string, Material> roleMaterials = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
        readonly Material stoneMat;
        readonly Mesh cube;

        readonly MaterialPropertyBlock tileTint = new MaterialPropertyBlock();
        readonly MaterialPropertyBlock markTint = new MaterialPropertyBlock();
        readonly MaterialPropertyBlock captureTint = new MaterialPropertyBlock();
        readonly MaterialPropertyBlock hintPulseTint = new MaterialPropertyBlock();
        static readonly int SurfaceColor = Shader.PropertyToID("_Color");
        static readonly int ShadeMinProp = Shader.PropertyToID("_ShadeMin");

        readonly Color tileCalmColor, tileMimicColor, markGoldColor, flashDefaultColor, hintGlowColor, hintGlowBrightColor;
        readonly int columns;
        readonly float centerColumn;

        int visualSeed = 1337;
        int firstVisibleRow;
        float fallbackMouthOpening, closedEyeSeconds;
        float mimicBlend, mimicTarget;
        float forkPulseClock, startPulseClock, flameClock;
        float captureFlashTime;
        Color captureFlashColor;
        bool forkActive, startPulseActive;

        public RibbonView(Transform root, ThemeData theme, ThemeData defaults, int columns)
        {
            this.columns = columns;
            centerColumn = (columns - 1) * .5f;
            floorCells = new Transform[RowCount, columns];
            floorFilters = new MeshFilter[RowCount, columns];
            floorRenderers = new MeshRenderer[RowCount, columns];
            runeCells = new Transform[RowCount, columns];
            runeGlyphs = new Transform[RowCount, columns];
            runeGlyphRenderers = new MeshRenderer[RowCount, columns];
            marks = new Transform[RowCount, columns];
            markGoldRenderers = new MeshRenderer[RowCount, columns];
            markExists = new bool[RowCount, columns];
            markConsumed = new bool[RowCount, columns];
            markInWindow = new bool[RowCount, columns];
            markHiddenByMimic = new bool[RowCount, columns];
            markReveal = new float[RowCount, columns];

            var sample = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sample.SetActive(false);
            cube = sample.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(sample);

            belt = Group(root, "Ribbon");
            var tileMat = theme.tileDark ? theme.tileDark : defaults.tileDark;
            var glow = theme.highlightMaterial ? theme.highlightMaterial : defaults.highlightMaterial;
            var gold = theme.forkMaterial ? theme.forkMaterial : defaults.forkMaterial;
            var ivory = theme.riderMaterial ? theme.riderMaterial : defaults.riderMaterial;
            var ink = theme.inkMaterial ? theme.inkMaterial : defaults.inkMaterial;
            var rune = theme.runeMaterial ? theme.runeMaterial : defaults.runeMaterial;
            Shader surfaceShader = tileMat ? tileMat.shader : Shader.Find("Horse/Ride Surface");

            // Role palette matching Art/ material names (M_Stone, M_StoneDark, M_Rune, M_Flesh, M_Eye, ...)
            tileCalmColor = theme.stoneColor.a > 0 ? theme.stoneColor : Color.Lerp(theme.dark, theme.lightTile, .55f);
            tileMimicColor = Color.Lerp(tileCalmColor, new Color(.35f, .16f, .28f, 1f), .46f);
            markGoldColor = theme.amber;
            flashDefaultColor = theme.mint;
            hintGlowColor = theme.mint;
            hintGlowBrightColor = Color.Lerp(theme.mint, Color.white, .48f);

            stoneMat = RegisterRole("M_Stone", surfaceShader, tileCalmColor, .58f);
            RegisterRole("M_StoneDark", surfaceShader, theme.stoneDarkColor, .74f);
            RegisterRole("M_Rune", surfaceShader, theme.amber, 1f);
            RegisterRole("M_Flesh", surfaceShader, theme.fleshColor, .62f);
            RegisterRole("M_Throat", surfaceShader, theme.throatColor, .80f);
            RegisterRole("M_Teeth", surfaceShader, theme.ivory, .74f);
            RegisterRole("M_Eye", surfaceShader, theme.eyeColor, 1f);
            RegisterRole("M_Wood", surfaceShader, theme.woodColor, .60f);
            RegisterRole("M_Metal", surfaceShader, theme.metalColor, .54f);
            RegisterRole("M_Cloth", surfaceShader, theme.clothColor, .66f);
            RegisterRole("M_Flame", surfaceShader, theme.flameColor, 1f);
            RegisterRole("M_Knight_Body", surfaceShader, theme.knightBodyColor, .64f);
            RegisterRole("M_Knight_Accent", surfaceShader, theme.knightAccentColor, .82f);

            tileTint.SetColor(SurfaceColor, tileCalmColor);

            // Inspect & cache intact SM_Tile_Floor_00 (~70%) and cracked SM_Tile_Floor_01..03 (~30%)
            GameObject intactPrefab = theme.intactFloorTileModel
                ? theme.intactFloorTileModel
                : defaults ? defaults.intactFloorTileModel : null;
            if (intactPrefab)
            {
                var imf = intactPrefab.GetComponentInChildren<MeshFilter>(true);
                var imr = intactPrefab.GetComponentInChildren<MeshRenderer>(true);
                if (imf && imf.sharedMesh && imr)
                {
                    intactFloorMesh = imf.sharedMesh;
                    intactFloorMaterials = MapMaterialArray(imr.sharedMaterials);
                }
            }

            GameObject[] floorPrefabs = theme.floorTileModels != null && theme.floorTileModels.Length > 0
                ? theme.floorTileModels
                : defaults ? defaults.floorTileModels : null;
            if (floorPrefabs != null && floorPrefabs.Length > 0)
            {
                var validMeshes = new List<Mesh>(floorPrefabs.Length);
                var validMats = new List<Material[]>(floorPrefabs.Length);
                for (int i = 0; i < floorPrefabs.Length; i++)
                {
                    if (!floorPrefabs[i]) continue;
                    var mf = floorPrefabs[i].GetComponentInChildren<MeshFilter>(true);
                    var mr = floorPrefabs[i].GetComponentInChildren<MeshRenderer>(true);
                    if (!mf || !mf.sharedMesh || !mr) continue;
                    validMeshes.Add(mf.sharedMesh);
                    validMats.Add(MapMaterialArray(mr.sharedMaterials));
                }
                if (validMeshes.Count > 0)
                {
                    floorVariantMeshes = validMeshes.ToArray();
                    floorVariantMaterials = validMats.ToArray();
                    useArtFloor = true;
                }
            }
            else if (intactFloorMesh)
            {
                floorVariantMeshes = new[] { intactFloorMesh };
                floorVariantMaterials = new[] { intactFloorMaterials };
                useArtFloor = true;
            }

            GameObject runePrefab = theme.runeTileModel ? theme.runeTileModel : (defaults ? defaults.runeTileModel : null);
            useArtRune = runePrefab != null;

            GameObject mimicPrefab = theme.mimicTileModel ? theme.mimicTileModel : (defaults ? defaults.mimicTileModel : null);
            AnimationClip biteClip = theme.mimicBiteClip ? theme.mimicBiteClip : (defaults ? defaults.mimicBiteClip : null);
            useArtMimic = mimicPrefab != null;

            GameObject wallPrefab = theme.wallModel ? theme.wallModel : (defaults ? defaults.wallModel : null);
            GameObject torchPrefab = theme.torchModel ? theme.torchModel : (defaults ? defaults.torchModel : null);

            Mesh fallbackStrip = useArtFloor ? null : MakeUniformStrip(columns);

            for (int i = 0; i < rows.Length; i++)
            {
                rowIndices[i] = int.MinValue;
                var row = rows[i] = Group(belt, "Strip");

                if (useArtFloor)
                {
                    for (int c = 0; c < columns; c++)
                    {
                        var cell = floorCells[i, c] = Group(row, $"Floor_{c}");
                        cell.localPosition = new Vector3(c - centerColumn, TileYOffset, 0);
                        var mf = floorFilters[i, c] = cell.gameObject.AddComponent<MeshFilter>();
                        var mr = floorRenderers[i, c] = AddRenderer(cell);
                        mf.sharedMesh = floorVariantMeshes[0];
                        mr.sharedMaterials = floorVariantMaterials[0];
                    }
                }
                else
                {
                    Box(row, "Seam bed", new Vector3(0, -.11f, 0), new Vector3(columns - .015f, .12f, .992f), ink);
                    var tiles = Group(row, "Tiles");
                    tiles.gameObject.AddComponent<MeshFilter>().sharedMesh = fallbackStrip;
                    var mr = AddRenderer(tiles);
                    mr.sharedMaterial = tileMat;
                    mr.SetPropertyBlock(tileTint);
                    fallbackRowRenderers[i] = mr;
                }

                for (int c = 0; c < columns; c++)
                {
                    if (useArtRune)
                    {
                        var runeObj = Object.Instantiate(runePrefab, row);
                        runeObj.name = $"Rune_{c}";
                        var rt = runeCells[i, c] = runeObj.transform;
                        rt.localPosition = new Vector3(c - centerColumn, TileYOffset, 0);
                        rt.localRotation = Quaternion.identity;
                        ApplyRoleMaterials(rt);

                        Transform glyph = FindChildRecursive(rt, "SM_Tile_Rune_Glyph");
                        if (!glyph && rt.childCount > 0) glyph = rt.GetChild(0);
                        runeGlyphs[i, c] = glyph;
                        runeGlyphRenderers[i, c] = glyph ? glyph.GetComponent<MeshRenderer>() : null;
                        rt.gameObject.SetActive(false);
                    }
                    else
                    {
                        var mark = marks[i, c] = Group(row, "Mark");
                        mark.localPosition = new Vector3(c - centerColumn, .05f, 0);
                        mark.localRotation = Quaternion.Euler(0, 45, 0);
                        Box(mark, "Outline", Vector3.zero, new Vector3(.36f, .04f, .36f), ink);
                        var goldBox = Box(mark, "Gold", new Vector3(0, .025f, 0), new Vector3(.27f, .04f, .27f), gold);
                        markGoldRenderers[i, c] = goldBox.GetComponent<MeshRenderer>();
                        mark.gameObject.SetActive(false);
                    }
                }

                // Side dungeon walls (SM_Wall) with staggered wall torches (SM_Torch) every 4 modules per side
                if (wallPrefab)
                {
                    var leftWall = Object.Instantiate(wallPrefab, row).transform;
                    leftWall.name = "Wall_Left";
                    leftWall.localPosition = new Vector3(-centerColumn - WallHalfOffset, TileYOffset, 0);
                    leftWall.localRotation = Quaternion.Euler(0, 90f, 0);
                    ApplyRoleMaterials(leftWall);

                    var rightWall = Object.Instantiate(wallPrefab, row).transform;
                    rightWall.name = "Wall_Right";
                    rightWall.localPosition = new Vector3(centerColumn + WallHalfOffset, TileYOffset, 0);
                    rightWall.localRotation = Quaternion.Euler(0, -90f, 0);
                    ApplyRoleMaterials(rightWall);

                    if (torchPrefab)
                    {
                        if (i % 4 == 1) AttachTorch(leftWall, torchPrefab, "Torch_Left");
                        if (i % 4 == 3) AttachTorch(rightWall, torchPrefab, "Torch_Right");
                    }
                }

                row.gameObject.SetActive(false);
            }

            // Legal-move highlight frames (open center so 3D floor cracks, raised runes & mimic stay fully legible)
            for (int i = 0; i < hints.Length; i++)
            {
                var hint = hints[i] = Group(belt, "Legal landing");
                if (useArtFloor || useArtRune)
                {
                    BuildPerimeterHighlight(hint, ink, glow, out hintMintRenderers[i]);
                }
                else
                {
                    Box(hint, "Border", Vector3.zero, new Vector3(.92f, .025f, .92f), ink);
                    var inset = Box(hint, "Inset", new Vector3(0, .012f, 0), new Vector3(.83f, .025f, .83f), glow);
                    hintMintRenderers[i] = new[] { inset.GetComponent<MeshRenderer>() };

                    var badge = fallbackBadges[i] = Group(hint, "Fork");
                    badge.localPosition = new Vector3(0, .062f, 0);
                    badge.localRotation = Quaternion.Euler(0, 45, 0);
                    Box(badge, "Outline", Vector3.zero, new Vector3(.38f, .05f, .38f), ink);
                    Box(badge, "Gold", new Vector3(0, .03f, 0), new Vector3(.28f, .055f, .28f), gold);
                }
                hint.gameObject.SetActive(false);
            }

            // Compact bright capture flash diamond played briefly when landing on a mark
            captureFlash = Group(belt, "Capture flash");
            captureFlash.localRotation = Quaternion.Euler(0, 45, 0);
            var flashBox = Box(captureFlash, "Glow", Vector3.zero, new Vector3(.48f, .07f, .48f), rune);
            captureFlashRenderer = flashBox.GetComponent<MeshRenderer>();
            captureFlash.gameObject.SetActive(false);

            // Pooled 3D SM_Tile_Mimic instances with A_Mimic_Bite PlayableGraph
            if (useArtMimic)
            {
                for (int i = 0; i < mimicSlots.Length; i++)
                    mimicSlots[i] = new MimicSlot(belt, mimicPrefab, biteClip, ApplyRoleMaterials, i);
            }
            else
            {
                fallbackMimicTile = Group(belt, "Open Mimic prediction");
                Box(fallbackMimicTile, "Throat", Vector3.zero, new Vector3(.68f, .07f, .65f), ink);
                var jawTint = new MaterialPropertyBlock();
                jawTint.SetColor(SurfaceColor, theme.danger);
                for (int i = 0; i < fallbackJaws.Length; i++)
                {
                    float side = i == 0 ? -1 : 1;
                    var jaw = fallbackJaws[i] = Group(fallbackMimicTile, "Jaw");
                    Box(jaw, "Lip", Vector3.zero, new Vector3(.67f, .075f, .105f), defaults.runeMaterial)
                        .GetComponent<MeshRenderer>().SetPropertyBlock(jawTint);
                    for (int tooth = -2; tooth <= 2; tooth++)
                    {
                        var tip = Box(jaw, "Tooth", new Vector3(tooth * .116f, .032f, -side * .065f),
                            new Vector3(.082f, .058f, .082f), ivory);
                        tip.localRotation = Quaternion.Euler(0, 45, 0);
                    }
                }
                fallbackMimicTile.gameObject.SetActive(false);
            }

            for (int i = 0; i < closedEyes.Length; i++)
                closedEyes[i] = MakeClosedEye(ink, ivory);

            // Knight actor: SM_Knight + A_Knight_Land on child SM_Knight_Body (falls back to geometric knight)
            actor = Group(belt, "Knight");
            GameObject knightPrefab = theme.horseModel ? theme.horseModel : (defaults ? defaults.horseModel : null);
            AnimationClip landClip = theme.knightLandClip ? theme.knightLandClip : (defaults ? defaults.knightLandClip : null);
            if (knightPrefab)
            {
                useArtKnight = true;
                var model = Object.Instantiate(knightPrefab, actor);
                model.name = "SM_Knight";
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                ApplyRoleMaterials(model.transform);
                knightBody = FindChildRecursive(model.transform, "SM_Knight_Body");

                if (landClip)
                {
                    var animator = model.GetComponent<Animator>();
                    if (!animator) animator = model.AddComponent<Animator>();
                    animator.applyRootMotion = false;
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    knightLandLength = landClip.length;
                    knightGraph = PlayableGraph.Create("KnightLand");
                    knightGraph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                    var output = AnimationPlayableOutput.Create(knightGraph, "KnightOut", animator);
                    knightLandPlayable = AnimationClipPlayable.Create(knightGraph, landClip);
                    knightLandPlayable.SetApplyFootIK(false);
                    knightLandPlayable.SetApplyPlayableIK(false);
                    output.SetSourcePlayable(knightLandPlayable);
                    knightGraph.Play();
                    EvaluateKnightLand(0f);
                }
            }
            else
            {
                Box(actor, "Base outline", new Vector3(0, .046f, 0), new Vector3(.72f, .09f, .72f), ink);
                Box(actor, "Base", new Vector3(0, .11f, 0), new Vector3(.62f, .13f, .62f), ivory);
                Box(actor, "Collar", new Vector3(0, .20f, 0), new Vector3(.45f, .10f, .49f), ink);
                Box(actor, "Neck", new Vector3(0, .41f, -.055f), new Vector3(.3f, .46f, .32f), ivory);
                Box(actor, "Mane", new Vector3(0, .46f, -.23f), new Vector3(.23f, .44f, .11f), ink);
                Box(actor, "Head", new Vector3(0, .66f, .09f), new Vector3(.38f, .27f, .50f), ivory);
                foreach (float x in new[] { -.12f, .12f })
                    Box(actor, "Ear", new Vector3(x, .84f, -.06f), new Vector3(.09f, .17f, .11f), ivory);
                foreach (float x in new[] { -.191f, .191f })
                    Box(actor, "Eye", new Vector3(x, .69f, .14f), new Vector3(.015f, .06f, .07f), ink);
            }
        }

        Material RegisterRole(string roleName, Shader shader, Color color, float shadeMin)
        {
            var mat = new Material(shader)
            {
                name = roleName,
                enableInstancing = true
            };
            mat.SetColor(SurfaceColor, color);
            mat.SetFloat(ShadeMinProp, shadeMin);
            roleMaterials[roleName] = mat;
            owned.Add(mat);
            return mat;
        }

        Material ResolveRoleMaterial(Material source)
        {
            if (!source) return null;
            string name = source.name;
            if (string.IsNullOrEmpty(name)) return source;
            int instIdx = name.IndexOf(" (Instance)", StringComparison.Ordinal);
            if (instIdx >= 0) name = name.Substring(0, instIdx);
            if (roleMaterials.TryGetValue(name, out Material mapped)) return mapped;
            // Prefix match fallback (e.g. M_Stone.001) — check longer role names first (M_StoneDark before M_Stone)
            Material best = null;
            int bestLen = 0;
            foreach (var kv in roleMaterials)
            {
                if (name.StartsWith(kv.Key, StringComparison.OrdinalIgnoreCase) && kv.Key.Length > bestLen)
                {
                    best = kv.Value;
                    bestLen = kv.Key.Length;
                }
            }
            return best ? best : source;
        }

        Material[] MapMaterialArray(Material[] source)
        {
            if (source == null) return Array.Empty<Material>();
            var mapped = new Material[source.Length];
            for (int i = 0; i < source.Length; i++)
                mapped[i] = ResolveRoleMaterial(source[i]);
            return mapped;
        }

        void ApplyRoleMaterials(Transform root)
        {
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                ConfigureRenderer(r);
                r.sharedMaterials = MapMaterialArray(r.sharedMaterials);
            }
        }

        void AttachTorch(Transform wall, GameObject torchPrefab, string name)
        {
            var torch = Object.Instantiate(torchPrefab, wall).transform;
            torch.name = name;
            torch.localPosition = new Vector3(0f, .66f, .246f);
            torch.localRotation = Quaternion.identity;
            ApplyRoleMaterials(torch);
            Transform flame = FindChildRecursive(torch, "SM_Torch_Flame");
            if (flame) torchFlames.Add(flame);
        }

        void BuildPerimeterHighlight(Transform parent, Material ink, Material glow, out MeshRenderer[] mintBars)
        {
            // Dark outer bevel rim underneath glowing mint bars for razor-sharp readability over stone
            const float rimH = .016f, rimY = .008f;
            Box(parent, "RimN", new Vector3(0, rimY, .44f), new Vector3(.97f, rimH, .11f), ink);
            Box(parent, "RimS", new Vector3(0, rimY, -.44f), new Vector3(.97f, rimH, .11f), ink);
            Box(parent, "RimE", new Vector3(.44f, rimY, 0), new Vector3(.11f, rimH, .78f), ink);
            Box(parent, "RimW", new Vector3(-.44f, rimY, 0), new Vector3(.11f, rimH, .78f), ink);

            // Bright glowing mint frame bars leaving the 0.75x0.75 center open for SM_Tile_Rune_Glyph & floor cracks
            const float barH = .024f, barY = .018f, barThick = .092f, barOffset = .432f;
            mintBars = new MeshRenderer[4];
            mintBars[0] = Box(parent, "MintN", new Vector3(0, barY, barOffset), new Vector3(.94f, barH, barThick), glow).GetComponent<MeshRenderer>();
            mintBars[1] = Box(parent, "MintS", new Vector3(0, barY, -barOffset), new Vector3(.94f, barH, barThick), glow).GetComponent<MeshRenderer>();
            mintBars[2] = Box(parent, "MintE", new Vector3(barOffset, barY, 0), new Vector3(barThick, barH, .78f), glow).GetComponent<MeshRenderer>();
            mintBars[3] = Box(parent, "MintW", new Vector3(-barOffset, barY, 0), new Vector3(barThick, barH, .78f), glow).GetComponent<MeshRenderer>();
        }

        Transform MakeClosedEye(Material ink, Material ivory)
        {
            var eye = Group(belt, "Closed eye");
            Box(eye, "Plaque", Vector3.zero, new Vector3(.79f, .38f, .055f), ink);
            Box(eye, "Lid center", new Vector3(0, -.015f, -.043f), new Vector3(.34f, .048f, .026f), ivory);
            for (int side = -1; side <= 1; side += 2)
            {
                var lid = Box(eye, "Lid edge", new Vector3(side * .224f, .011f, -.043f),
                    new Vector3(.15f, .048f, .026f), ivory);
                lid.localRotation = Quaternion.Euler(0, 0, side * 21);
            }
            for (int i = -1; i <= 1; i++)
            {
                var lash = Box(eye, "Lash", new Vector3(i * .15f, -.069f, -.044f),
                    new Vector3(.037f, .10f, .027f), ivory);
                lash.localRotation = Quaternion.Euler(0, 0, i * 23);
            }
            eye.gameObject.SetActive(false);
            return eye;
        }

        static Transform FindChildRecursive(Transform root, string exactName)
        {
            if (root.name == exactName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindChildRecursive(root.GetChild(i), exactName);
                if (found) return found;
            }
            return null;
        }

        static Transform Group(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        static void ConfigureRenderer(MeshRenderer renderer)
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        static MeshRenderer AddRenderer(Transform t)
        {
            var renderer = t.gameObject.AddComponent<MeshRenderer>();
            ConfigureRenderer(renderer);
            return renderer;
        }

        Transform Box(Transform parent, string name, Vector3 position, Vector3 size, Material material)
        {
            var t = Group(parent, name);
            t.localPosition = position;
            t.localScale = size;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = cube;
            AddRenderer(t).sharedMaterial = material;
            return t;
        }

        Mesh MakeUniformStrip(int cols)
        {
            var cells = new CombineInstance[cols];
            for (int i = 0; i < cells.Length; i++)
            {
                cells[i].mesh = cube;
                cells[i].transform = Matrix4x4.TRS(new Vector3(i - centerColumn, -.086f, 0),
                    Quaternion.identity, new Vector3(.946f, .17f, .946f));
            }
            var mesh = new Mesh { name = "Uniform ribbon strip" };
            mesh.CombineMeshes(cells, true, true);
            owned.Add(mesh);
            return mesh;
        }

        public float MimicTintBlend => mimicBlend;

        public void SetMimicPhase(bool active)
        {
            mimicTarget = active ? 1f : 0f;
        }

        public void SetStartPulse(bool active)
        {
            if (startPulseActive == active) return;
            startPulseActive = active;
            startPulseClock = 0;
            if (!active) ResetHintPulseVisuals();
        }

        void ResetHintPulseVisuals()
        {
            for (int i = 0; i < hints.Length; i++)
            {
                hints[i].localScale = Vector3.one;
                Vector3 p = hints[i].localPosition;
                hints[i].localPosition = new Vector3(p.x, .012f, p.z);
                if (hintMintRenderers[i] == null) continue;
                for (int b = 0; b < hintMintRenderers[i].Length; b++)
                    if (hintMintRenderers[i][b]) hintMintRenderers[i][b].SetPropertyBlock(null);
            }
        }

        public void ResetRows(int runVisualSeed = 1337)
        {
            visualSeed = runVisualSeed;
            firstVisibleRow = 0;
            mimicBlend = mimicTarget = 0;
            forkPulseClock = startPulseClock = 0;
            forkActive = startPulseActive = false;
            forkMarkCount = 0;
            captureFlashTime = 0;
            captureFlash.gameObject.SetActive(false);
            knightLanding = false;
            knightLandTime = 0f;
            if (knightGraph.IsValid()) EvaluateKnightLand(0f);
            ResetHintPulseVisuals();
            HideClosedFork();
            HideAllMimics();
            ApplyTileTint();
            for (int i = 0; i < rows.Length; i++)
            {
                rowIndices[i] = int.MinValue;
                rows[i].gameObject.SetActive(false);
                for (int c = 0; c < columns; c++)
                {
                    markExists[i, c] = false;
                    markConsumed[i, c] = false;
                    markInWindow[i, c] = false;
                    markHiddenByMimic[i, c] = false;
                    markReveal[i, c] = 0;
                    if (useArtFloor && floorCells[i, c]) floorCells[i, c].gameObject.SetActive(true);
                    if (useArtRune && runeCells[i, c]) runeCells[i, c].gameObject.SetActive(false);
                    if (!useArtRune && marks[i, c]) marks[i, c].gameObject.SetActive(false);
                }
            }
        }

        public void SpawnRow(RowData data)
        {
            int slot = ModSlot(data.Index);
            var row = rows[slot];
            rowIndices[slot] = data.Index;
            row.localPosition = new Vector3(0, 0, data.Index);
            if (!useArtFloor && fallbackRowRenderers[slot])
                fallbackRowRenderers[slot].SetPropertyBlock(tileTint);

            // Separate deterministic visual-only RNG per (visualSeed, rowIndex, col):
            // ~70% intact SM_Tile_Floor_00, ~30% cracked SM_Tile_Floor_01..03
            for (int col = 0; col < columns; col++)
            {
                if (useArtFloor)
                {
                    uint h = VisualHash(visualSeed, data.Index, col);
                    int quarterTurn = (int)((h >> 8) & 3u);
                    if (intactFloorMesh && (h % 100u) < 70u)
                    {
                        floorFilters[slot, col].sharedMesh = intactFloorMesh;
                        floorRenderers[slot, col].sharedMaterials = intactFloorMaterials;
                    }
                    else
                    {
                        int variant = (int)((h >> 10) % (uint)floorVariantMeshes.Length);
                        floorFilters[slot, col].sharedMesh = floorVariantMeshes[variant];
                        floorRenderers[slot, col].sharedMaterials = floorVariantMaterials[variant];
                    }
                    floorCells[slot, col].localRotation = Quaternion.Euler(0f, quarterTurn * 90f, 0f);
                    floorCells[slot, col].gameObject.SetActive(true);
                }

                markExists[slot, col] = data.HasMark(col);
                markConsumed[slot, col] = false;
                markInWindow[slot, col] = false;
                markHiddenByMimic[slot, col] = false;
                markReveal[slot, col] = 0;
                if (useArtRune && runeCells[slot, col])
                    runeCells[slot, col].gameObject.SetActive(false);
                if (!useArtRune && marks[slot, col])
                    marks[slot, col].gameObject.SetActive(false);
            }
            row.gameObject.SetActive(true);
        }

        /// <summary>
        /// Shows marks (SM_Tile_Rune) ONLY on the next 2 knight moves ahead (the 2..4 legal landing tiles
        /// from origin AND the next knight step from each of them). Distant rows stay ordinary floor tiles.
        /// Passed rows (row &lt;= origin.Row) immediately hide unconsumed marks and revert to ordinary floor.
        /// </summary>
        public void UpdateMarkVisibility(Cell origin, bool snapReveal = false)
        {
            for (int slot = 0; slot < RowCount; slot++)
            {
                int rowIdx = rowIndices[slot];
                bool passed = rowIdx <= origin.Row;
                for (int col = 0; col < columns; col++)
                {
                    markInWindow[slot, col] = false;
                    if (passed && markExists[slot, col])
                    {
                        markConsumed[slot, col] = true;
                        markReveal[slot, col] = 0;
                        SetCellTileVisual(slot, col, showRune: false);
                    }
                }
            }

            for (int d1 = 0; d1 < JumpDirs.Count; d1++)
            {
                Cell s1 = ((JumpDir)d1).Apply(origin);
                if (s1.Col < 0 || s1.Col >= columns) continue;
                EnableMarkInWindow(s1, snapReveal);

                for (int d2 = 0; d2 < JumpDirs.Count; d2++)
                {
                    Cell s2 = ((JumpDir)d2).Apply(s1);
                    if (s2.Col < 0 || s2.Col >= columns) continue;
                    EnableMarkInWindow(s2, snapReveal);
                }
            }
        }

        void EnableMarkInWindow(Cell cell, bool snapReveal)
        {
            int slot = ModSlot(cell.Row);
            if (rowIndices[slot] != cell.Row) return;
            if (!markExists[slot, cell.Col] || markConsumed[slot, cell.Col]) return;
            markInWindow[slot, cell.Col] = true;
            if (snapReveal && !markHiddenByMimic[slot, cell.Col])
            {
                markReveal[slot, cell.Col] = 1f;
                ApplyMarkVisual(slot, cell.Col);
            }
        }

        /// <summary>
        /// Immediately hides the mark on the landed tile (reverts SM_Tile_Rune to ordinary SM_Tile_Floor)
        /// and plays a short bright capture flash.
        /// </summary>
        public void ConsumeMark(Cell cell, Color flashColor)
        {
            int slot = ModSlot(cell.Row);
            if (rowIndices[slot] == cell.Row && cell.Col >= 0 && cell.Col < columns)
            {
                markConsumed[slot, cell.Col] = true;
                markInWindow[slot, cell.Col] = false;
                markReveal[slot, cell.Col] = 0;
                SetCellTileVisual(slot, cell.Col, showRune: false);
            }

            captureFlashColor = flashColor;
            captureFlashTime = CaptureFlashSeconds;
            captureFlash.localPosition = new Vector3(cell.Col - centerColumn, .058f, cell.Row);
            captureFlash.localScale = Vector3.one * .72f;
            captureTint.SetColor(SurfaceColor, flashColor);
            captureFlashRenderer.SetPropertyBlock(captureTint);
            captureFlash.gameObject.SetActive(true);
        }

        /// <summary>
        /// Called ONLY on landing when the player is READ ("ПРОЧИТАН!").
        /// Swaps the tile to SM_Tile_Mimic and plays A_Mimic_Bite (or snaps shut if already open in tutorial).
        /// </summary>
        public void TriggerMimicBite(Cell cell)
        {
            int slot = ModSlot(cell.Row);
            if (rowIndices[slot] == cell.Row && cell.Col >= 0 && cell.Col < columns)
            {
                markConsumed[slot, cell.Col] = true;
                markInWindow[slot, cell.Col] = false;
                markReveal[slot, cell.Col] = 0;
                markHiddenByMimic[slot, cell.Col] = true;
                HideUnderlyingCellForMimic(slot, cell.Col);
            }

            if (useArtMimic)
            {
                // If this exact cell already has an open tutorial Mimic, snap it shut from its open pose!
                MimicSlot existing = FindMimicAt(cell);
                if (existing != null)
                {
                    existing.TriggerBiteFromCurrent();
#if DEVELOPMENT_BUILD
                    LogMimicState("bite_from_open", existing);
#endif
                    return;
                }

                MimicSlot m = AcquireMimicSlot();
                m.PlayFullBite(cell, centerColumn);
#if DEVELOPMENT_BUILD
                LogMimicState("reveal_bite", m);
#endif
            }
            else if (fallbackMimicTile)
            {
                fallbackMimicTile.localPosition = new Vector3(cell.Col - centerColumn, .13f, cell.Row);
                fallbackMouthOpening = 0;
                PositionFallbackJaws();
                fallbackMimicTile.gameObject.SetActive(true);
            }
        }

        public void SweepBefore(int index)
        {
            for (; firstVisibleRow < index; firstVisibleRow++)
            {
                int slot = ModSlot(firstVisibleRow);
                if (rowIndices[slot] == firstVisibleRow)
                    rows[slot].gameObject.SetActive(false);
            }

            if (useArtMimic)
            {
                for (int i = 0; i < mimicSlots.Length; i++)
                {
                    if (mimicSlots[i] != null && mimicSlots[i].active && mimicSlots[i].cell.Row < index)
                        mimicSlots[i].Hide();
                }
            }
        }

        public Cell CellAt(Vector3 worldPoint)
        {
            Vector3 local = belt.InverseTransformPoint(worldPoint);
            return new Cell(Mathf.FloorToInt(local.x + centerColumn + .5f), Mathf.FloorToInt(local.z + .5f));
        }

        public Vector3 LandingPoint(Cell cell) => belt.TransformPoint(cell.Col - centerColumn, .031f, cell.Row);

        public void ShowMoves(IReadOnlyList<LegalMove> moves, bool isFork, JumpDir? openPrediction = null)
        {
            if (fallbackMimicTile) fallbackMimicTile.gameObject.SetActive(false);
            HideClosedFork();
            ResetForkRuneGlyphs();

            // Smoothly close any open tutorial Mimic from a previous window once player has moved on
            if (useArtMimic)
            {
                for (int m = 0; m < mimicSlots.Length; m++)
                    mimicSlots[m]?.BeginClose();
            }

            forkMarkCount = 0;
            forkActive = isFork && moves.Count > 0;
            if (forkActive) forkPulseClock = 0;

            for (int i = 0; i < hints.Length; i++)
            {
                bool show = i < moves.Count;
                if (!show)
                {
                    hints[i].gameObject.SetActive(false);
                    continue;
                }
                var move = moves[i];
                // Exception: tutorial open fork reveals SM_Tile_Mimic open in advance!
                // On ALL closed forks (openPrediction == null), BOTH marks remain identical SM_Tile_Rune!
                bool revealed = move.Dir == openPrediction;
                // Hide green landing frame on an open-jaw tutorial Mimic so mint bars never slice into its mouth
                hints[i].gameObject.SetActive(!(useArtMimic && revealed));
                hints[i].localPosition = new Vector3(move.Target.Col - centerColumn, .012f, move.Target.Row);
                hints[i].localScale = Vector3.one;
                if (!startPulseActive && hintMintRenderers[i] != null)
                {
                    for (int b = 0; b < hintMintRenderers[i].Length; b++)
                        if (hintMintRenderers[i][b]) hintMintRenderers[i][b].SetPropertyBlock(null);
                }
                if (isFork && move.HasMark && !revealed && forkMarkCount < forkMarkCells.Length)
                {
                    forkMarkCells[forkMarkCount++] = move.Target;
                    int fSlot = ModSlot(move.Target.Row);
                    if (rowIndices[fSlot] == move.Target.Row && !markConsumed[fSlot, move.Target.Col])
                    {
                        markInWindow[fSlot, move.Target.Col] = true;
                        markReveal[fSlot, move.Target.Col] = 1f;
                        ApplyMarkVisual(fSlot, move.Target.Col);
                    }
                }

                if (!useArtRune && fallbackBadges[i])
                {
                    bool showBadge = isFork && move.HasMark && !revealed;
                    fallbackBadges[i].gameObject.SetActive(showBadge);
                    if (showBadge)
                    {
                        fallbackBadges[i].localScale = Vector3.one;
                        fallbackBadges[i].localPosition = new Vector3(0, .062f, 0);
                    }
                }

                if (!revealed) continue;

                int slot = ModSlot(move.Target.Row);
                if (rowIndices[slot] == move.Target.Row)
                {
                    markHiddenByMimic[slot, move.Target.Col] = true;
                    HideUnderlyingCellForMimic(slot, move.Target.Col);
                }

                if (useArtMimic)
                {
                    MimicSlot m = FindMimicAt(move.Target) ?? AcquireMimicSlot();
                    m.PlaceOpenAndHold(move.Target, centerColumn);
#if DEVELOPMENT_BUILD
                    LogMimicState("open_tutorial", m);
#endif
                }
                else if (fallbackMimicTile)
                {
                    fallbackMimicTile.localPosition = new Vector3(move.Target.Col - centerColumn, .13f, move.Target.Row);
                    fallbackMouthOpening = 0;
                    PositionFallbackJaws();
                    fallbackMimicTile.gameObject.SetActive(true);
                }
            }
        }

        public void ShowClosedFork(IReadOnlyList<LegalMove> moves, Quaternion rotation)
        {
            HideClosedFork();
            int eyeIndex = 0;
            for (int i = 0; i < moves.Count && eyeIndex < closedEyes.Length; i++)
            {
                var move = moves[i];
                if (!move.HasMark) continue;
                var eye = closedEyes[eyeIndex++];
                eye.localPosition = new Vector3(move.Target.Col - centerColumn, .18f, move.Target.Row + .50f);
                eye.localScale = Vector3.one * .78f;
                eye.rotation = rotation;
                eye.gameObject.SetActive(true);
            }
            closedEyeSeconds = 1f;
        }

        public void HideClosedFork()
        {
            closedEyeSeconds = 0;
            foreach (var eye in closedEyes) eye.gameObject.SetActive(false);
        }

        public void TriggerKnightLand()
        {
            if (!useArtKnight || !knightGraph.IsValid()) return;
            knightLanding = true;
            knightLandTime = 0f;
#if DEVELOPMENT_BUILD
            knightLandLogged = false;
#endif
            EvaluateKnightLand(0f);
        }

        void EvaluateKnightLand(float timeSec)
        {
            if (!knightGraph.IsValid()) return;
            knightLandPlayable.SetTime(timeSec);
            knightGraph.Evaluate(0f);
        }

        public void AnimateVisuals(float dt)
        {
            // 0. Animate 3D SM_Knight landing squash (A_Knight_Land on child SM_Knight_Body)
            if (knightLanding && knightGraph.IsValid())
            {
                knightLandTime += dt;
                if (knightLandTime >= knightLandLength)
                {
                    knightLandTime = knightLandLength;
                    knightLanding = false;
                }
                EvaluateKnightLand(knightLandTime);
#if DEVELOPMENT_BUILD
                if (!knightLandLogged && knightLandTime >= .025f && knightBody)
                {
                    knightLandLogged = true;
                    Vector3 s = knightBody.localScale;
                    Debug.Log($"RideKnightLand t={knightLandTime:F3}s bodyScale=({s.x:F2},{s.y:F2},{s.z:F2})");
                }
#endif
            }

            // 1. Animate 3D SM_Tile_Mimic PlayableGraphs (open-hold or A_Mimic_Bite)
            if (useArtMimic)
            {
                for (int i = 0; i < mimicSlots.Length; i++)
                    mimicSlots[i]?.Tick(dt);
            }
            else if (fallbackMimicTile && fallbackMimicTile.gameObject.activeSelf && fallbackMouthOpening < 1)
            {
                fallbackMouthOpening = Mathf.Min(1, fallbackMouthOpening + dt / .14f);
                PositionFallbackJaws();
            }

            if (closedEyeSeconds > 0)
            {
                closedEyeSeconds -= dt;
                if (closedEyeSeconds <= 0) HideClosedFork();
            }

            // 2. Smooth Mimic phase tint shift on M_Stone ONLY (preserves dark cracks, runes, eyes, flames!)
            if (!Mathf.Approximately(mimicBlend, mimicTarget))
            {
                mimicBlend = Mathf.MoveTowards(mimicBlend, mimicTarget, dt / .32f);
                ApplyTileTint();
            }

            // 3. Synchronized identical pulsation on BOTH fork marks (never leaks which tile is Mimic)
            if (forkActive && forkMarkCount > 0)
            {
                forkPulseClock += dt;
                float wave = .5f + .5f * Mathf.Sin(forkPulseClock * 6.8f);
                if (useArtRune)
                {
                    float scaleXZ = Mathf.Lerp(.94f, 1.13f, wave);
                    Color pulseCol = Color.Lerp(markGoldColor, Color.white, .44f * wave);
                    markTint.SetColor(SurfaceColor, pulseCol);
                    for (int i = 0; i < forkMarkCount; i++)
                    {
                        Cell c = forkMarkCells[i];
                        int slot = ModSlot(c.Row);
                        if (rowIndices[slot] != c.Row || markConsumed[slot, c.Col] || markHiddenByMimic[slot, c.Col]) continue;
                        if (runeGlyphs[slot, c.Col])
                        {
                            runeGlyphs[slot, c.Col].localScale = new Vector3(scaleXZ, 1f, scaleXZ);
                            runeGlyphs[slot, c.Col].localPosition = Vector3.zero;
                        }
                        if (runeGlyphRenderers[slot, c.Col])
                            runeGlyphRenderers[slot, c.Col].SetPropertyBlock(markTint);
                    }
                }
                else
                {
                    float scaleMul = Mathf.Lerp(.90f, 1.24f, wave);
                    float hoverY = Mathf.Lerp(.060f, .105f, wave);
                    for (int i = 0; i < fallbackBadges.Length; i++)
                    {
                        if (!fallbackBadges[i] || !fallbackBadges[i].gameObject.activeSelf) continue;
                        fallbackBadges[i].localScale = new Vector3(scaleMul, 1f + .18f * wave, scaleMul);
                        fallbackBadges[i].localPosition = new Vector3(0, hoverY, 0);
                    }
                }
            }

            // 3b. Gentle start pulsation on the 2..4 highlighted cells before the first move
            if (startPulseActive)
            {
                startPulseClock += dt;
                float wave = .5f + .5f * Mathf.Sin(startPulseClock * 4.2f);
                float scale = Mathf.Lerp(.96f, 1.055f, wave);
                float liftY = Mathf.Lerp(.010f, .034f, wave);
                hintPulseTint.SetColor(SurfaceColor, Color.Lerp(hintGlowColor, hintGlowBrightColor, wave));
                for (int i = 0; i < hints.Length; i++)
                {
                    if (!hints[i].gameObject.activeSelf) continue;
                    Vector3 p = hints[i].localPosition;
                    hints[i].localPosition = new Vector3(p.x, liftY, p.z);
                    hints[i].localScale = new Vector3(scale, 1f, scale);
                    if (hintMintRenderers[i] == null) continue;
                    for (int b = 0; b < hintMintRenderers[i].Length; b++)
                        if (hintMintRenderers[i][b]) hintMintRenderers[i][b].SetPropertyBlock(hintPulseTint);
                }
            }

            // 4. Smooth fade-in / fade-out of marks entering or leaving the 2-move horizon
            float step = dt / MarkFadeSeconds;
            for (int slot = 0; slot < RowCount; slot++)
            {
                if (!rows[slot].gameObject.activeSelf) continue;
                for (int col = 0; col < columns; col++)
                {
                    float target = markInWindow[slot, col] && markExists[slot, col] && !markConsumed[slot, col] && !markHiddenByMimic[slot, col] ? 1f : 0f;
                    float cur = markReveal[slot, col];
                    if (Mathf.Approximately(cur, target)) continue;
                    cur = Mathf.MoveTowards(cur, target, target > cur ? step : step * 1.6f);
                    markReveal[slot, col] = cur;
                    ApplyMarkVisual(slot, col);
                }
            }

            // 5. Compact bright capture flash on landed mark
            if (captureFlashTime > 0)
            {
                captureFlashTime = Mathf.Max(0, captureFlashTime - dt);
                float t = 1f - captureFlashTime / CaptureFlashSeconds;
                float scale = t < .25f
                    ? Mathf.Lerp(.70f, 1.02f, t / .25f)
                    : Mathf.Lerp(1.02f, .05f, (t - .25f) / .75f);
                captureFlash.localScale = new Vector3(scale, Mathf.Lerp(1.1f, .3f, t), scale);
                captureTint.SetColor(SurfaceColor, Color.Lerp(Color.white, captureFlashColor, Mathf.Min(1f, t * 1.4f)));
                captureFlashRenderer.SetPropertyBlock(captureTint);
                if (captureFlashTime <= 0) captureFlash.gameObject.SetActive(false);
            }

            // 6. Subtle wall torch flame flicker (only active flames)
            if (torchFlames.Count > 0)
            {
                flameClock += dt;
                for (int i = 0; i < torchFlames.Count; i++)
                {
                    Transform fl = torchFlames[i];
                    if (!fl || !fl.gameObject.activeInHierarchy) continue;
                    float phase = flameClock * (7.2f + (i % 3) * 1.1f) + i * 1.7f;
                    float sy = 1f + .14f * Mathf.Sin(phase) + .06f * Mathf.Sin(phase * 2.3f);
                    float sxz = 1f - .06f * Mathf.Sin(phase);
                    fl.localScale = new Vector3(sxz, sy, sxz);
                }
            }
        }

        void ApplyTileTint()
        {
            Color c = Color.Lerp(tileCalmColor, tileMimicColor, mimicBlend);
            if (stoneMat) stoneMat.SetColor(SurfaceColor, c);
            if (!useArtFloor)
            {
                tileTint.SetColor(SurfaceColor, c);
                for (int i = 0; i < fallbackRowRenderers.Length; i++)
                    if (fallbackRowRenderers[i]) fallbackRowRenderers[i].SetPropertyBlock(tileTint);
            }
        }

        void SetCellTileVisual(int slot, int col, bool showRune)
        {
            if (markHiddenByMimic[slot, col])
            {
                HideUnderlyingCellForMimic(slot, col);
                return;
            }
            if (useArtRune)
            {
                if (runeCells[slot, col]) runeCells[slot, col].gameObject.SetActive(showRune);
                if (useArtFloor && floorCells[slot, col]) floorCells[slot, col].gameObject.SetActive(!showRune);
            }
            else
            {
                if (marks[slot, col]) marks[slot, col].gameObject.SetActive(showRune);
            }
        }

        void HideUnderlyingCellForMimic(int slot, int col)
        {
            if (useArtFloor && floorCells[slot, col]) floorCells[slot, col].gameObject.SetActive(false);
            if (useArtRune && runeCells[slot, col]) runeCells[slot, col].gameObject.SetActive(false);
            if (!useArtRune && marks[slot, col]) marks[slot, col].gameObject.SetActive(false);
        }

        void ApplyMarkVisual(int slot, int col)
        {
            float v = markReveal[slot, col];
            if (v <= .01f || markHiddenByMimic[slot, col])
            {
                SetCellTileVisual(slot, col, showRune: false);
                return;
            }

            SetCellTileVisual(slot, col, showRune: true);
            float ease = v * v * (3f - 2f * v);
            Color tileNow = Color.Lerp(tileCalmColor, tileMimicColor, mimicBlend);

            if (useArtRune)
            {
                Transform glyph = runeGlyphs[slot, col];
                if (glyph)
                {
                    // Scale XZ and rise slightly out of plate top (y=0.30) without detaching above the stone
                    glyph.localScale = new Vector3(ease, 1f, ease);
                    glyph.localPosition = new Vector3(0f, Mathf.Lerp(-.026f, 0f, ease), 0f);
                }
                if (runeGlyphRenderers[slot, col])
                {
                    if (ease >= .99f)
                        runeGlyphRenderers[slot, col].SetPropertyBlock(null);
                    else
                    {
                        markTint.SetColor(SurfaceColor, Color.Lerp(tileNow, markGoldColor, ease));
                        runeGlyphRenderers[slot, col].SetPropertyBlock(markTint);
                    }
                }
            }
            else if (marks[slot, col])
            {
                marks[slot, col].localScale = new Vector3(ease, ease, ease);
                markTint.SetColor(SurfaceColor, Color.Lerp(tileNow, markGoldColor, ease));
                markGoldRenderers[slot, col].SetPropertyBlock(markTint);
            }
        }

        void ResetForkRuneGlyphs()
        {
            if (!useArtRune) return;
            for (int i = 0; i < forkMarkCount; i++)
            {
                Cell c = forkMarkCells[i];
                int slot = ModSlot(c.Row);
                if (rowIndices[slot] != c.Row) continue;
                if (runeGlyphs[slot, c.Col])
                {
                    runeGlyphs[slot, c.Col].localScale = Vector3.one;
                    runeGlyphs[slot, c.Col].localPosition = Vector3.zero;
                }
                if (runeGlyphRenderers[slot, c.Col])
                    runeGlyphRenderers[slot, c.Col].SetPropertyBlock(null);
            }
        }

        MimicSlot FindMimicAt(Cell cell)
        {
            for (int i = 0; i < mimicSlots.Length; i++)
                if (mimicSlots[i] != null && mimicSlots[i].active && mimicSlots[i].cell == cell)
                    return mimicSlots[i];
            return null;
        }

        MimicSlot AcquireMimicSlot()
        {
            // Prefer an inactive slot; otherwise recycle oldest slot and restore its old cell floor if still in view
            for (int i = 0; i < mimicSlots.Length; i++)
                if (mimicSlots[i] != null && !mimicSlots[i].active)
                    return mimicSlots[i];
            MimicSlot recycled = mimicSlots[nextMimicSlot++ % mimicSlots.Length];
            if (recycled.active)
            {
                int oldSlot = ModSlot(recycled.cell.Row);
                if (rowIndices[oldSlot] == recycled.cell.Row)
                {
                    markHiddenByMimic[oldSlot, recycled.cell.Col] = false;
                    SetCellTileVisual(oldSlot, recycled.cell.Col, showRune: false);
                }
                recycled.Hide();
            }
            return recycled;
        }

        void HideAllMimics()
        {
            for (int i = 0; i < mimicSlots.Length; i++)
                mimicSlots[i]?.Hide();
            if (fallbackMimicTile) fallbackMimicTile.gameObject.SetActive(false);
        }

#if DEVELOPMENT_BUILD
        static void LogMimicState(string mode, MimicSlot slot)
        {
            float jawRot = slot.jawFar ? slot.jawFar.localEulerAngles.x : -1f;
            Debug.Log($"RideMimic mode={mode} cell={slot.cell} clipLen={slot.clipLength:F2}s jawFarX={jawRot:F1}");
        }
#endif

        void PositionFallbackJaws()
        {
            float separation = Mathf.Lerp(.14f, .24f, Mathf.SmoothStep(0, 1, fallbackMouthOpening));
            fallbackJaws[0].localPosition = new Vector3(0, .068f, -separation);
            fallbackJaws[1].localPosition = new Vector3(0, .068f, separation);
        }

        public void Pose(float column, float row, float height, float squash, float scroll)
        {
            belt.localPosition = new Vector3(0, 0, -scroll);
            float x = column - centerColumn;
            actor.localPosition = new Vector3(x, height, row);
            // When SM_Knight is wired, A_Knight_Land animates child SM_Knight_Body cleanly
            actor.localScale = useArtKnight
                ? Vector3.one
                : new Vector3(1f + squash * .45f, 1f - squash, 1f + squash * .45f);
        }

        static uint VisualHash(int seed, int row, int col)
        {
            unchecked
            {
                uint h = (uint)seed * 2654435761u;
                h ^= (uint)(row + 0x9E3779B9) * 2246822519u;
                h ^= (uint)(col + 17) * 3266489917u;
                h ^= h >> 15;
                h *= 2246822519u;
                h ^= h >> 13;
                return h;
            }
        }

        static int ModSlot(int index)
        {
            int m = index % RowCount;
            return m < 0 ? m + RowCount : m;
        }

        public void Dispose()
        {
            if (knightGraph.IsValid()) knightGraph.Destroy();
            for (int i = 0; i < mimicSlots.Length; i++)
                mimicSlots[i]?.Dispose();
            foreach (var asset in owned) Object.Destroy(asset);
        }
    }
}
