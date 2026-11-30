using System.Collections.Generic;
using Horse.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Horse.Gameplay
{
    // Every strip and hint lives for the lifetime of the scene.
    internal sealed class RibbonView
    {
        const int RowCount = 24;
        const float MarkFadeSeconds = .24f;
        const float CaptureFlashSeconds = .16f;

        readonly Transform[] rows = new Transform[RowCount];
        readonly MeshRenderer[] rowTileRenderers = new MeshRenderer[RowCount];
        readonly int[] rowIndices = new int[RowCount];
        readonly Transform[,] marks;
        readonly MeshRenderer[,] markGoldRenderers;
        readonly bool[,] markExists;
        readonly bool[,] markConsumed;
        readonly bool[,] markInWindow;
        readonly bool[,] markHiddenByHint;
        readonly float[,] markReveal;

        readonly Transform[] hints = new Transform[JumpDirs.Count], badges = new Transform[JumpDirs.Count];
        readonly MeshRenderer[] hintInsetRenderers = new MeshRenderer[JumpDirs.Count];
        readonly Transform[] jaws = new Transform[2], closedEyes = new Transform[2];
        readonly Transform actor, belt;
        readonly Transform mimicTile, captureFlash;
        readonly MeshRenderer captureFlashRenderer;
        readonly List<Object> owned = new List<Object>();
        readonly Mesh cube;
        readonly MaterialPropertyBlock tileTint = new MaterialPropertyBlock();
        readonly MaterialPropertyBlock markTint = new MaterialPropertyBlock();
        readonly MaterialPropertyBlock captureTint = new MaterialPropertyBlock();
        readonly MaterialPropertyBlock hintPulseTint = new MaterialPropertyBlock();
        static readonly int SurfaceColor = Shader.PropertyToID("_Color");

        readonly Color tileCalmColor, tileMimicColor, markGoldColor, flashDefaultColor, hintGlowColor, hintGlowBrightColor;
        readonly int columns;
        readonly float centerColumn;

        int firstVisibleRow;
        float mouthOpening, closedEyeSeconds;
        float mimicBlend, mimicTarget;
        float forkPulseClock, startPulseClock;
        float captureFlashTime;
        Color captureFlashColor;
        bool forkActive, startPulseActive;

        public RibbonView(Transform root, ThemeData theme, ThemeData defaults, int columns)
        {
            this.columns = columns;
            centerColumn = (columns - 1) * .5f;
            marks = new Transform[RowCount, columns];
            markGoldRenderers = new MeshRenderer[RowCount, columns];
            markExists = new bool[RowCount, columns];
            markConsumed = new bool[RowCount, columns];
            markInWindow = new bool[RowCount, columns];
            markHiddenByHint = new bool[RowCount, columns];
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

            // Uniform single-tone stone palette (no checkerboard), shifting subtly during Mimic phase
            tileCalmColor = Color.Lerp(theme.dark, theme.lightTile, .36f);
            tileMimicColor = Color.Lerp(tileCalmColor, new Color(.31f, .14f, .24f, 1f), .48f);
            markGoldColor = theme.amber;
            flashDefaultColor = theme.mint;
            hintGlowColor = theme.mint;
            hintGlowBrightColor = Color.Lerp(theme.mint, Color.white, .46f);
            tileTint.SetColor(SurfaceColor, tileCalmColor);

            Mesh strip = theme.tileModel ? null : MakeUniformStrip(columns);
            for (int i = 0; i < rows.Length; i++)
            {
                rowIndices[i] = int.MinValue;
                var row = rows[i] = Group(belt, "Strip");
                // Dark seam bed underneath tiles gives subtle crisp grout lines without checkerboard
                Box(row, "Seam bed", new Vector3(0, -.11f, 0), new Vector3(columns - .015f, .12f, .992f), ink);

                if (theme.tileModel == null)
                {
                    var tiles = Group(row, "Tiles");
                    tiles.gameObject.AddComponent<MeshFilter>().sharedMesh = strip;
                    var mr = AddRenderer(tiles);
                    mr.sharedMaterial = tileMat;
                    mr.SetPropertyBlock(tileTint);
                    rowTileRenderers[i] = mr;
                }
                else
                {
                    for (int c = 0; c < columns; c++)
                    {
                        var tile = Object.Instantiate(theme.tileModel, row).transform;
                        tile.localPosition = new Vector3(c - centerColumn, 0, 0);
                        ApplyOverride(tile, tileMat);
                    }
                }

                for (int c = 0; c < columns; c++)
                {
                    var mark = marks[i, c] = Group(row, "Mark");
                    mark.localPosition = new Vector3(c - centerColumn, .05f, 0);
                    mark.localRotation = Quaternion.Euler(0, 45, 0);
                    Box(mark, "Outline", Vector3.zero, new Vector3(.36f, .04f, .36f), ink);
                    var goldBox = Box(mark, "Gold", new Vector3(0, .025f, 0), new Vector3(.27f, .04f, .27f), gold);
                    markGoldRenderers[i, c] = goldBox.GetComponent<MeshRenderer>();
                    mark.gameObject.SetActive(false);
                }
                row.gameObject.SetActive(false);
            }

            for (int i = 0; i < hints.Length; i++)
            {
                var hint = hints[i] = Group(belt, "Legal landing");
                Box(hint, "Border", Vector3.zero, new Vector3(.92f, .025f, .92f), ink);
                var inset = Box(hint, "Inset", new Vector3(0, .012f, 0), new Vector3(.83f, .025f, .83f), glow);
                hintInsetRenderers[i] = inset.GetComponent<MeshRenderer>();
                if (theme.forkModel)
                {
                    var badge = badges[i] = Object.Instantiate(theme.forkModel, hint).transform;
                    badge.localPosition = new Vector3(0, .075f, 0);
                    ApplyOverride(badge, gold);
                }
                else
                {
                    var badge = badges[i] = Group(hint, "Fork");
                    badge.localPosition = new Vector3(0, .062f, 0);
                    badge.localRotation = Quaternion.Euler(0, 45, 0);
                    Box(badge, "Outline", Vector3.zero, new Vector3(.38f, .05f, .38f), ink);
                    Box(badge, "Gold", new Vector3(0, .03f, 0), new Vector3(.28f, .055f, .28f), gold);
                }
            }

            // Compact bright capture flash diamond played briefly when landing on a mark
            captureFlash = Group(belt, "Capture flash");
            captureFlash.localRotation = Quaternion.Euler(0, 45, 0);
            var flashBox = Box(captureFlash, "Glow", Vector3.zero, new Vector3(.48f, .07f, .48f), rune);
            captureFlashRenderer = flashBox.GetComponent<MeshRenderer>();
            captureFlash.gameObject.SetActive(false);

            mimicTile = Group(belt, "Open Mimic prediction");
            Box(mimicTile, "Throat", Vector3.zero, new Vector3(.68f, .07f, .65f), ink);
            var jawTint = new MaterialPropertyBlock();
            jawTint.SetColor(SurfaceColor, theme.danger);
            for (int i = 0; i < jaws.Length; i++)
            {
                float side = i == 0 ? -1 : 1;
                var jaw = jaws[i] = Group(mimicTile, "Jaw");
                Box(jaw, "Lip", Vector3.zero, new Vector3(.67f, .075f, .105f), defaults.runeMaterial)
                    .GetComponent<MeshRenderer>().SetPropertyBlock(jawTint);
                for (int tooth = -2; tooth <= 2; tooth++)
                {
                    var tip = Box(jaw, "Tooth", new Vector3(tooth * .116f, .032f, -side * .065f),
                        new Vector3(.082f, .058f, .082f), ivory);
                    tip.localRotation = Quaternion.Euler(0, 45, 0);
                }
            }
            mimicTile.gameObject.SetActive(false);
            for (int i = 0; i < closedEyes.Length; i++)
                closedEyes[i] = MakeClosedEye(ink, ivory);

            actor = Group(belt, "Knight");
            if (theme.horseModel)
            {
                var model = Object.Instantiate(theme.horseModel, actor);
                ApplyOverride(model.transform, ivory);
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

        static void ApplyOverride(Transform model, Material material)
        {
            if (!material) return;
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
                renderer.sharedMaterial = material;
        }

        static Transform Group(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        static MeshRenderer AddRenderer(Transform t)
        {
            var renderer = t.gameObject.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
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
            // Uniform single-tone stone tiles separated by crisp subtle seams (no checkerboard).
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
                hints[i].localPosition = new Vector3(p.x, .018f, p.z);
                if (hintInsetRenderers[i]) hintInsetRenderers[i].SetPropertyBlock(null);
            }
        }

        public void ResetRows()
        {
            firstVisibleRow = 0;
            mimicBlend = mimicTarget = 0;
            forkPulseClock = startPulseClock = 0;
            forkActive = startPulseActive = false;
            ResetHintPulseVisuals();
            captureFlashTime = 0;
            captureFlash.gameObject.SetActive(false);
            HideClosedFork();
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
                    markHiddenByHint[i, c] = false;
                    markReveal[i, c] = 0;
                    marks[i, c].gameObject.SetActive(false);
                }
            }
        }

        public void SpawnRow(RowData data)
        {
            int slot = ModSlot(data.Index);
            var row = rows[slot];
            rowIndices[slot] = data.Index;
            row.localPosition = new Vector3(0, 0, data.Index);
            if (rowTileRenderers[slot]) rowTileRenderers[slot].SetPropertyBlock(tileTint);
            for (int col = 0; col < columns; col++)
            {
                markExists[slot, col] = data.HasMark(col);
                markConsumed[slot, col] = false;
                markInWindow[slot, col] = false;
                markHiddenByHint[slot, col] = false;
                markReveal[slot, col] = 0;
                marks[slot, col].gameObject.SetActive(false);
            }
            row.gameObject.SetActive(true);
        }

        /// <summary>
        /// Shows marks ONLY on the next 2 knight moves ahead (the 2..4 legal landing tiles
        /// from origin AND the next knight step from each of them). Distant rows stay clean tiles.
        /// Passed rows (row &lt;= origin.Row) immediately hide their marks.
        /// </summary>
        public void UpdateMarkVisibility(Cell origin, bool snapReveal = false)
        {
            // Clear previous visibility flags; immediately hide marks on or behind origin.Row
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
                        marks[slot, col].gameObject.SetActive(false);
                    }
                }
            }

            // Compute step 1 (2..4 legal moves) and step 2 (legal moves from each step 1 landing)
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
            if (snapReveal && !markHiddenByHint[slot, cell.Col])
            {
                markReveal[slot, cell.Col] = 1f;
                ApplyMarkVisual(slot, cell.Col);
            }
        }

        /// <summary>
        /// Immediately hides the mark on the landed tile (turning it into a normal tile)
        /// and plays a short bright flash burst at that position.
        /// </summary>
        public void ConsumeMark(Cell cell, Color flashColor)
        {
            int slot = ModSlot(cell.Row);
            if (rowIndices[slot] == cell.Row && cell.Col >= 0 && cell.Col < columns)
            {
                markConsumed[slot, cell.Col] = true;
                markInWindow[slot, cell.Col] = false;
                markReveal[slot, cell.Col] = 0;
                marks[slot, cell.Col].gameObject.SetActive(false);
            }

            captureFlashColor = flashColor;
            captureFlashTime = CaptureFlashSeconds;
            captureFlash.localPosition = new Vector3(cell.Col - centerColumn, .085f, cell.Row);
            captureFlash.localScale = Vector3.one * .75f;
            captureTint.SetColor(SurfaceColor, flashColor);
            captureFlashRenderer.SetPropertyBlock(captureTint);
            captureFlash.gameObject.SetActive(true);
        }

        public void SweepBefore(int index)
        {
            for (; firstVisibleRow < index; firstVisibleRow++)
            {
                int slot = ModSlot(firstVisibleRow);
                if (rowIndices[slot] == firstVisibleRow)
                    rows[slot].gameObject.SetActive(false);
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
            mimicTile.gameObject.SetActive(false);
            HideClosedFork();
            for (int s = 0; s < RowCount; s++)
                for (int c = 0; c < columns; c++)
                    markHiddenByHint[s, c] = false;

            forkActive = isFork && moves.Count > 0;
            if (forkActive) forkPulseClock = 0;

            for (int i = 0; i < hints.Length; i++)
            {
                bool show = i < moves.Count;
                hints[i].gameObject.SetActive(show);
                if (!show) continue;
                var move = moves[i];
                hints[i].localPosition = new Vector3(move.Target.Col - centerColumn, .018f, move.Target.Row);
                hints[i].localScale = Vector3.one;
                if (!startPulseActive && hintInsetRenderers[i]) hintInsetRenderers[i].SetPropertyBlock(null);
                bool revealed = move.Dir == openPrediction;
                bool showBadge = isFork && move.HasMark && !revealed;
                badges[i].gameObject.SetActive(showBadge);
                if (showBadge || revealed)
                {
                    int slot = ModSlot(move.Target.Row);
                    if (rowIndices[slot] == move.Target.Row)
                    {
                        markHiddenByHint[slot, move.Target.Col] = true;
                        marks[slot, move.Target.Col].gameObject.SetActive(false);
                    }
                }
                if (showBadge)
                {
                    badges[i].localScale = Vector3.one;
                    badges[i].localPosition = new Vector3(0, .062f, 0);
                }
                if (!revealed) continue;
                mimicTile.localPosition = new Vector3(move.Target.Col - centerColumn, .13f, move.Target.Row);
                mouthOpening = 0;
                PositionJaws();
                mimicTile.gameObject.SetActive(true);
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

        public void AnimateVisuals(float dt)
        {
            // 1. Open Mimic jaw opening animation & closed-eye timer
            if (mimicTile.gameObject.activeSelf && mouthOpening < 1)
            {
                mouthOpening = Mathf.Min(1, mouthOpening + dt / .14f);
                PositionJaws();
            }
            if (closedEyeSeconds > 0)
            {
                closedEyeSeconds -= dt;
                if (closedEyeSeconds <= 0) HideClosedFork();
            }

            // 2. Smooth Mimic phase ribbon tint transition
            if (!Mathf.Approximately(mimicBlend, mimicTarget))
            {
                mimicBlend = Mathf.MoveTowards(mimicBlend, mimicTarget, dt / .32f);
                ApplyTileTint();
            }

            // 3. Synchronized identical pulsation on BOTH fork badges (never reveals which is Mimic)
            if (forkActive)
            {
                forkPulseClock += dt;
                float wave = .5f + .5f * Mathf.Sin(forkPulseClock * 6.8f);
                float scaleMul = Mathf.Lerp(.90f, 1.24f, wave);
                float hoverY = Mathf.Lerp(.060f, .105f, wave);
                for (int i = 0; i < badges.Length; i++)
                {
                    if (!badges[i].gameObject.activeSelf) continue;
                    badges[i].localScale = new Vector3(scaleMul, 1f + .18f * wave, scaleMul);
                    badges[i].localPosition = new Vector3(0, hoverY, 0);
                }
            }

            // 3b. Gentle start pulsation on the 2..4 highlighted cells before the first move
            if (startPulseActive)
            {
                startPulseClock += dt;
                float wave = .5f + .5f * Mathf.Sin(startPulseClock * 4.2f);
                float scale = Mathf.Lerp(.94f, 1.07f, wave);
                float liftY = Mathf.Lerp(.016f, .042f, wave);
                hintPulseTint.SetColor(SurfaceColor, Color.Lerp(hintGlowColor, hintGlowBrightColor, wave));
                for (int i = 0; i < hints.Length; i++)
                {
                    if (!hints[i].gameObject.activeSelf) continue;
                    Vector3 p = hints[i].localPosition;
                    hints[i].localPosition = new Vector3(p.x, liftY, p.z);
                    hints[i].localScale = new Vector3(scale, 1f, scale);
                    if (hintInsetRenderers[i]) hintInsetRenderers[i].SetPropertyBlock(hintPulseTint);
                }
            }

            // 4. Smooth fade-in / fade-out of marks entering or leaving the 2-move horizon
            float step = dt / MarkFadeSeconds;
            for (int slot = 0; slot < RowCount; slot++)
            {
                if (!rows[slot].gameObject.activeSelf) continue;
                for (int col = 0; col < columns; col++)
                {
                    float target = markInWindow[slot, col] && markExists[slot, col] && !markConsumed[slot, col] && !markHiddenByHint[slot, col] ? 1f : 0f;
                    float cur = markReveal[slot, col];
                    if (Mathf.Approximately(cur, target)) continue;
                    cur = Mathf.MoveTowards(cur, target, target > cur ? step : step * 1.6f);
                    markReveal[slot, col] = cur;
                    ApplyMarkVisual(slot, col);
                }
            }

            // 5. Compact bright capture flash on landed mark (pops bright then shrinks cleanly away)
            if (captureFlashTime > 0)
            {
                captureFlashTime = Mathf.Max(0, captureFlashTime - dt);
                float t = 1f - captureFlashTime / CaptureFlashSeconds;
                float scale = t < .25f
                    ? Mathf.Lerp(.70f, 1.05f, t / .25f)
                    : Mathf.Lerp(1.05f, .05f, (t - .25f) / .75f);
                captureFlash.localScale = new Vector3(scale, Mathf.Lerp(1.1f, .3f, t), scale);
                captureTint.SetColor(SurfaceColor, Color.Lerp(Color.white, captureFlashColor, Mathf.Min(1f, t * 1.4f)));
                captureFlashRenderer.SetPropertyBlock(captureTint);
                if (captureFlashTime <= 0) captureFlash.gameObject.SetActive(false);
            }
        }

        void ApplyTileTint()
        {
            Color c = Color.Lerp(tileCalmColor, tileMimicColor, mimicBlend);
            tileTint.SetColor(SurfaceColor, c);
            for (int i = 0; i < rowTileRenderers.Length; i++)
                if (rowTileRenderers[i]) rowTileRenderers[i].SetPropertyBlock(tileTint);
        }

        void ApplyMarkVisual(int slot, int col)
        {
            float v = markReveal[slot, col];
            Transform m = marks[slot, col];
            if (v <= .01f)
            {
                m.gameObject.SetActive(false);
                return;
            }
            if (!m.gameObject.activeSelf) m.gameObject.SetActive(true);
            float ease = v * v * (3f - 2f * v);
            m.localScale = new Vector3(ease, ease, ease);
            Color tileNow = Color.Lerp(tileCalmColor, tileMimicColor, mimicBlend);
            markTint.SetColor(SurfaceColor, Color.Lerp(tileNow, markGoldColor, ease));
            markGoldRenderers[slot, col].SetPropertyBlock(markTint);
        }

        void PositionJaws()
        {
            float separation = Mathf.Lerp(.14f, .24f, Mathf.SmoothStep(0, 1, mouthOpening));
            jaws[0].localPosition = new Vector3(0, .068f, -separation);
            jaws[1].localPosition = new Vector3(0, .068f, separation);
        }

        public void Pose(float column, float row, float height, float squash, float scroll)
        {
            belt.localPosition = new Vector3(0, 0, -scroll);
            float x = column - centerColumn;
            actor.localPosition = new Vector3(x, height, row);
            actor.localScale = new Vector3(1f + squash * .45f, 1f - squash, 1f + squash * .45f);
        }

        static int ModSlot(int index)
        {
            int m = index % RowCount;
            return m < 0 ? m + RowCount : m;
        }

        public void Dispose()
        {
            foreach (var asset in owned) Object.Destroy(asset);
        }
    }
}
