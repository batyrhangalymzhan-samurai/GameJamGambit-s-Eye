using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Horse.Gameplay
{
    // Every strip and hint lives for the lifetime of the scene.
    internal sealed class RibbonView
    {
        const int RowCount = 24;
        readonly Transform[] rows = new Transform[RowCount];
        readonly Transform[] hints = new Transform[4], badges = new Transform[4];
        readonly Transform actor, belt;
        readonly List<Object> owned = new List<Object>();
        readonly Mesh cube;
        readonly Material baseMaterial, glow;
        readonly int tintId;
        readonly Color glowColor;

        public RibbonView(Transform root, ThemeData theme)
        {
            var sample = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube = sample.GetComponent<MeshFilter>().sharedMesh;
            baseMaterial = sample.GetComponent<MeshRenderer>().sharedMaterial;
            sample.SetActive(false);
            Object.Destroy(sample);

            belt = Group(root, "Ribbon");
            var dark = Surface(theme.tileDark, theme.dark);
            var light = Surface(theme.tileLight, theme.lightTile);
            glow = Surface(theme.highlightMaterial, theme.mint, true);
            tintId = Shader.PropertyToID(glow.HasProperty("_BaseColor") ? "_BaseColor" : "_Color");
            glowColor = glow.HasProperty(tintId) ? glow.GetColor(tintId) : theme.mint;
            var gold = Surface(theme.forkMaterial, theme.amber);
            var ivory = Surface(theme.riderMaterial, theme.ivory);
            Material[] normal = { dark, light }, reversed = { light, dark };
            Mesh strip = MakeStrip();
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
                    for (int c = 0; c < 5; c++)
                    {
                        var tile = Object.Instantiate(theme.tileModel, row).transform;
                        tile.localPosition = new Vector3(c - 2, 0, 0);
                        var material = ((i + c) & 1) == 0 ? theme.tileDark : theme.tileLight;
                        ApplyOverride(tile, material);
                    }
                }
                row.gameObject.SetActive(false);
            }
            for (int i = 0; i < 4; i++)
            {
                var hint = hints[i] = Group(belt, "Legal landing");
                Box(hint, "Inset", Vector3.zero, new Vector3(.81f, .026f, .81f), glow);
                var badge = badges[i] = theme.forkModel ? Object.Instantiate(theme.forkModel, hint).transform
                                                       : Box(hint, "Fork", Vector3.zero, new Vector3(.28f,.09f,.28f), gold);
                badge.localPosition = new Vector3(0, .095f, 0);
                if (!theme.forkModel) badge.localRotation = Quaternion.Euler(0, 45, 0);
                else ApplyOverride(badge, theme.forkMaterial);
            }
            actor = Group(belt, "Knight");
            if (theme.horseModel)
            {
                var model = Object.Instantiate(theme.horseModel, actor);
                ApplyOverride(model.transform, theme.riderMaterial);
            }
            else
            {
                Box(actor, "Base", new Vector3(0,.075f,0), new Vector3(.56f,.15f,.59f), ivory);
                Box(actor, "Collar", new Vector3(0,.18f,0), new Vector3(.4f,.1f,.45f), gold);
                Box(actor, "Neck", new Vector3(0,.41f,-.055f), new Vector3(.3f,.46f,.32f), ivory);
                Box(actor, "Mane", new Vector3(0,.46f,-.23f), new Vector3(.19f,.44f,.09f), gold);
                Box(actor, "Head", new Vector3(0,.66f,.09f), new Vector3(.38f,.27f,.50f), ivory);
                foreach (float x in new[] { -.12f, .12f })
                    Box(actor, "Ear", new Vector3(x,.84f,-.06f), new Vector3(.09f,.17f,.11f), ivory);
            }
        }

        static void ApplyOverride(Transform model, Material material)
        {
            if (!material) return;
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
                renderer.sharedMaterial = material;
        }

        Material Surface(Material source, Color color, bool animated = false)
        {
            if (source && !animated) return source;
            var material = new Material(source ? source : baseMaterial);
            if (!source) material.color = color;
            owned.Add(material);
            return material;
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

        Mesh MakeStrip()
        {
            // All five cells share one mesh with two alternating submeshes.
            var cells = new CombineInstance[5];
            for (int i = 0; i < cells.Length; i++)
            {
                cells[i].mesh = cube;
                cells[i].transform = Matrix4x4.TRS(new Vector3(i - 2, -.086f, 0),
                    Quaternion.identity, new Vector3(.976f,.17f,.976f));
            }
            var mesh = new Mesh { name = "Five unit cells" };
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

        public void SpawnRow(int index)
        {
            var row = rows[(index % RowCount + RowCount) % RowCount];
            row.localPosition = new Vector3(0, 0, index);
            row.gameObject.SetActive(true);
        }

        public void ShowMoves(IReadOnlyList<LegalMove> moves)
        {
            for (int i = 0; i < hints.Length; i++)
            {
                bool show = i < moves.Count;
                hints[i].gameObject.SetActive(show);
                if (!show) continue;
                var move = moves[i];
                hints[i].localPosition = new Vector3(move.Target.Column - 2, .018f, move.Target.Row);
                badges[i].gameObject.SetActive(move.Fork);
            }
        }

        public void Pose(float column, float row, float height, float squash, float scroll)
        {
            belt.localPosition = new Vector3(0, 0, -scroll);
            float x = column - 2;
            actor.localPosition = new Vector3(x, height, row);
            actor.localScale = new Vector3(1f + squash * .45f, 1f - squash, 1f + squash * .45f);
            if (glow.HasProperty(tintId))
                glow.SetColor(tintId, glowColor * (.89f + .09f * Mathf.Sin(Time.unscaledTime * 3)));
        }

        public void Dispose()
        {
            foreach (var asset in owned) Object.Destroy(asset);
        }
    }
}
