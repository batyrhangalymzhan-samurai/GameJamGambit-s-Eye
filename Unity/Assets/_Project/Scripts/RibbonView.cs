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
        readonly Transform[] rows = new Transform[RowCount];
        readonly Transform[,] marks;
        readonly Transform[] hints = new Transform[JumpDirs.Count], badges = new Transform[JumpDirs.Count];
        readonly Transform[] jaws = new Transform[2], closedEyes = new Transform[2];
        readonly Transform actor, belt, runeWall;
        readonly Transform mimicTile;
        readonly List<Object> owned = new List<Object>();
        readonly Mesh cube;
        readonly MeshRenderer[] runeSegments = new MeshRenderer[5];
        readonly MaterialPropertyBlock runeTint = new MaterialPropertyBlock();
        static readonly int SurfaceColor = Shader.PropertyToID("_Color");
        readonly Color runeIdle, runeBright;
        readonly float centerColumn;
        int firstVisibleRow;
        float mouthOpening, closedEyeSeconds;

        public RibbonView(Transform root, ThemeData theme, ThemeData defaults, int columns)
        {
            centerColumn = (columns - 1) * .5f;
            marks = new Transform[RowCount, columns];
            var sample = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sample.SetActive(false);
            cube = sample.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(sample);

            belt = Group(root, "Ribbon");
            var dark = theme.tileDark ? theme.tileDark : defaults.tileDark;
            var light = theme.tileLight ? theme.tileLight : defaults.tileLight;
            var glow = theme.highlightMaterial ? theme.highlightMaterial : defaults.highlightMaterial;
            var gold = theme.forkMaterial ? theme.forkMaterial : defaults.forkMaterial;
            var ivory = theme.riderMaterial ? theme.riderMaterial : defaults.riderMaterial;
            var ink = theme.inkMaterial ? theme.inkMaterial : defaults.inkMaterial;
            var rune = theme.runeMaterial ? theme.runeMaterial : defaults.runeMaterial;
            runeIdle = Color.Lerp(theme.dark, theme.dark * .5f, .55f);
            runeBright = Color.Lerp(theme.amber, theme.ivory, .45f);
            runeWall = Group(root, "Mimic wall");
            Box(runeWall, "Outer stone", Vector3.zero, new Vector3(1.73f, .75f, .19f), dark);
            Box(runeWall, "Recess", new Vector3(0, 0, -.10f), new Vector3(1.52f, .57f, .04f), ink);
            int segment = 0;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int half = -1; half <= 1; half += 2)
                {
                    var stroke = Box(runeWall, "Eye outline",
                        new Vector3(side * .295f, half * .108f, -.144f),
                        new Vector3(.64f, .045f, .04f), rune);
                    stroke.localRotation = Quaternion.Euler(0, 0, -side * half * 20);
                    runeSegments[segment++] = stroke.GetComponent<MeshRenderer>();
                }
            }
            var pupil = Box(runeWall, "Pupil", new Vector3(0, 0, -.146f), new Vector3(.21f, .21f, .06f), rune);
            pupil.localRotation = Quaternion.Euler(0, 0, 45);
            runeSegments[segment] = pupil.GetComponent<MeshRenderer>();
            ShowMimicConfidence(0);
            Material[] normal = { dark, light }, reversed = { light, dark };
            Mesh strip = theme.tileModel ? null : MakeStrip(columns);
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i] = Group(belt, "Strip");
                if (theme.tileModel == null)
                {
                    row.gameObject.AddComponent<MeshFilter>().sharedMesh = strip;
                    AddRenderer(row).sharedMaterials = (i & 1) == 0 ? normal : reversed;
                }
                else
                {
                    for (int c = 0; c < columns; c++)
                    {
                        var tile = Object.Instantiate(theme.tileModel, row).transform;
                        tile.localPosition = new Vector3(c - centerColumn, 0, 0);
                        var material = ((i + c) & 1) == 0 ? dark : light;
                        ApplyOverride(tile, material);
                    }
                }
                for (int c = 0; c < columns; c++)
                {
                    var mark = marks[i, c] = Group(row, "Mark");
                    mark.localPosition = new Vector3(c - centerColumn, .05f, 0);
                    mark.localRotation = Quaternion.Euler(0, 45, 0);
                    Box(mark, "Outline", Vector3.zero, new Vector3(.36f, .04f, .36f), ink);
                    Box(mark, "Gold", new Vector3(0, .025f, 0), new Vector3(.27f, .04f, .27f), gold);
                }
                row.gameObject.SetActive(false);
            }
            for (int i = 0; i < hints.Length; i++)
            {
                var hint = hints[i] = Group(belt, "Legal landing");
                Box(hint, "Border", Vector3.zero, new Vector3(.93f, .025f, .93f), ink);
                Box(hint, "Inset", new Vector3(0, .012f, 0), new Vector3(.84f, .025f, .84f), glow);
                var badge = badges[i] = theme.forkModel ? Object.Instantiate(theme.forkModel, hint).transform
                                                       : Box(hint, "Fork", Vector3.zero, new Vector3(.28f,.09f,.28f), gold);
                badge.localPosition = new Vector3(0, .095f, 0);
                if (!theme.forkModel) badge.localRotation = Quaternion.Euler(0, 45, 0);
                else ApplyOverride(badge, gold);
            }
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
                Box(actor, "Base outline", new Vector3(0,.046f,0), new Vector3(.72f,.09f,.72f), ink);
                Box(actor, "Base", new Vector3(0,.11f,0), new Vector3(.62f,.13f,.62f), ivory);
                Box(actor, "Collar", new Vector3(0,.20f,0), new Vector3(.45f,.10f,.49f), ink);
                Box(actor, "Neck", new Vector3(0,.41f,-.055f), new Vector3(.3f,.46f,.32f), ivory);
                Box(actor, "Mane", new Vector3(0,.46f,-.23f), new Vector3(.23f,.44f,.11f), ink);
                Box(actor, "Head", new Vector3(0,.66f,.09f), new Vector3(.38f,.27f,.50f), ivory);
                foreach (float x in new[] { -.12f, .12f })
                    Box(actor, "Ear", new Vector3(x,.84f,-.06f), new Vector3(.09f,.17f,.11f), ivory);
                foreach (float x in new[] { -.191f, .191f })
                    Box(actor, "Eye", new Vector3(x,.69f,.14f), new Vector3(.015f,.06f,.07f), ink);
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

        Mesh MakeStrip(int columns)
        {
            // All cells share one mesh with two alternating submeshes.
            var cells = new CombineInstance[columns];
            for (int i = 0; i < cells.Length; i++)
            {
                cells[i].mesh = cube;
                cells[i].transform = Matrix4x4.TRS(new Vector3(i - centerColumn, -.086f, 0),
                    Quaternion.identity, new Vector3(.976f,.17f,.976f));
            }
            var mesh = new Mesh { name = "Ribbon strip" };
            mesh.CombineMeshes(cells, false);
            var even = new List<int>();
            var odd = new List<int>();
            for (int i = 0; i < cells.Length; i++)
                ((i & 1) == 0 ? even : odd).AddRange(mesh.GetTriangles(i));
            mesh.subMeshCount = 2;
            mesh.SetTriangles(even, 0);
            mesh.SetTriangles(odd, 1);
            owned.Add(mesh);
            return mesh;
        }

        public void ResetRows()
        {
            firstVisibleRow = 0;
            HideClosedFork();
            foreach (var row in rows) row.gameObject.SetActive(false);
        }

        public void SpawnRow(RowData data)
        {
            int slot = data.Index % RowCount;
            var row = rows[slot];
            row.localPosition = new Vector3(0, 0, data.Index);
            for (int col = 0; col < marks.GetLength(1); col++)
                marks[slot, col].gameObject.SetActive(data.HasMark(col));
            row.gameObject.SetActive(true);
        }

        public void SweepBefore(int index)
        {
            for (; firstVisibleRow < index; firstVisibleRow++)
            {
                var row = rows[firstVisibleRow % RowCount];
                if (Mathf.RoundToInt(row.localPosition.z) == firstVisibleRow)
                    row.gameObject.SetActive(false);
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
            for (int i = 0; i < hints.Length; i++)
            {
                bool show = i < moves.Count;
                hints[i].gameObject.SetActive(show);
                if (!show) continue;
                var move = moves[i];
                hints[i].localPosition = new Vector3(move.Target.Col - centerColumn, .018f, move.Target.Row);
                bool revealed = move.Dir == openPrediction;
                badges[i].gameObject.SetActive(isFork && move.HasMark && !revealed);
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
                eye.localPosition = new Vector3(move.Target.Col - centerColumn, .59f, move.Target.Row + .26f);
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

        public void AnimateMimicMarkers(float dt)
        {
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
        }

        void PositionJaws()
        {
            float separation = Mathf.Lerp(.14f, .24f, Mathf.SmoothStep(0, 1, mouthOpening));
            jaws[0].localPosition = new Vector3(0, .068f, -separation);
            jaws[1].localPosition = new Vector3(0, .068f, separation);
        }

        public void PlaceMimicWall(Camera camera, float viewportY)
        {
            runeWall.SetPositionAndRotation(camera.ViewportToWorldPoint(new Vector3(.5f, viewportY, 14f)),
                camera.transform.rotation);
        }

        public void ShowMimicConfidence(int percent)
        {
            float intensity = percent > 0 ? Mathf.Lerp(.26f, 1f, Mathf.InverseLerp(50, 100, percent)) : 0;
            runeTint.SetColor(SurfaceColor, Color.Lerp(runeIdle, runeBright, intensity));
            foreach (var segment in runeSegments)
                segment.SetPropertyBlock(runeTint);
        }

        public void Pose(float column, float row, float height, float squash, float scroll)
        {
            belt.localPosition = new Vector3(0, 0, -scroll);
            float x = column - centerColumn;
            actor.localPosition = new Vector3(x, height, row);
            actor.localScale = new Vector3(1f + squash * .45f, 1f - squash, 1f + squash * .45f);
        }

        public void Dispose()
        {
            foreach (var asset in owned) Object.Destroy(asset);
        }
    }
}
