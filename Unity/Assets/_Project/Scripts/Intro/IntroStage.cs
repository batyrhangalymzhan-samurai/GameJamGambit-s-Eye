using System.Collections.Generic;
using Horse.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using static Horse.Intro.IntroDirector;

namespace Horse.Intro
{
    internal sealed class IntroStage
    {
        sealed class Tile
        {
            internal Transform root;
            internal Renderer veil;
            internal Vector3 rest;
            internal float lightsOut;
        }

        readonly Transform root;
        readonly Camera camera;
        readonly Light key;
        readonly ThemeData theme;
        readonly List<Object> owned = new();
        readonly List<Tile> tiles = new();
        readonly List<Transform> clouds = new();
        readonly List<Vector3> cloudPositions = new();
        readonly Material sky, mist, porcelain, gold, softShadow;
        readonly Transform skyQuad;
        readonly MaterialPropertyBlock tileState = new();
        readonly CommandBuffer maskPass = new() { name = "Knight directional silhouette" };
        readonly RenderTexture mask;
        readonly Renderer[] knightMeshes;
        readonly int[] submeshCounts;
        readonly Mesh sparks;
        readonly Vector3[] sparkVertices = new Vector3[12 * 4];
        readonly Color[] sparkColors = new Color[12 * 4];
        readonly LineRenderer line;
        readonly Color litCloud, midCloud, darkCloud, rimCloud;
        readonly Vector3 castSlope;
        readonly Material maskInk;

        internal IntroStage(Transform parent, ThemeData dream, Camera lens, Light light, GameObject knight,
            Shader skyShader, Shader shadowShader, Shader glowShader)
        {
            root = parent;
            camera = lens;
            key = light;
            theme = dream;
            var bg = theme.backgroundTheme;
            porcelain = Copy(theme.riderMaterial, "Porcelain");
            gold = Copy(theme.highlightMaterial, "Burnished gold");
            porcelain.SetFloat("_Smoothness", .83f);
            porcelain.SetFloat("_ShadeMin", .74f);
            gold.SetFloat("_Metallic", .52f);
            gold.SetFloat("_Smoothness", .84f);
            gold.SetFloat("_ShadeMin", .72f);
            knightMeshes = knight.GetComponentsInChildren<Renderer>();
            submeshCounts = new int[knightMeshes.Length];
            for (int n = 0; n < knightMeshes.Length; n++)
            {
                var renderer = knightMeshes[n];
                var slots = renderer.sharedMaterials;
                submeshCounts[n] = slots.Length;
                for (int i = 0; i < slots.Length; i++)
                    slots[i] = slots[i] && slots[i].name.Contains("Accent") ? gold : porcelain;
                renderer.sharedMaterials = slots;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }

            sky = Make(skyShader, "Dream afterglow");
            sky.SetColor("_Zenith", Color.Lerp(bg.zenithColor, new Color(.055f,.04f,.18f), .7f));
            sky.SetColor("_Horizon", Color.Lerp(bg.horizonGlowColor, new Color(.84f,.49f,.43f), .55f));
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Painted evening sky";
            quad.transform.SetParent(camera.transform, false);
            quad.GetComponent<Collider>().enabled = false;
            var skyRenderer = quad.GetComponent<MeshRenderer>();
            skyRenderer.sharedMaterial = sky;
            skyRenderer.shadowCastingMode = ShadowCastingMode.Off;
            skyQuad = quad.transform;
            skyQuad.localPosition = new Vector3(0, 0, 75);

            mist = Make(bg.cloudShader, "Dream cloud banks");
            litCloud = Color.Lerp(bg.cloudLitColor, new Color(.77f,.61f,.68f), .74f);
            midCloud = Color.Lerp(bg.cloudMidColor, new Color(.34f,.31f,.55f), .75f);
            darkCloud = Color.Lerp(bg.cloudShadowColor, new Color(.13f,.12f,.30f), .76f);
            rimCloud = Color.Lerp(bg.cloudRimColor, new Color(.94f,.73f,.61f), .72f);
            for (int i = 0; i < 18; i++)
            {
                float theta = (i * 137.508f + 18f) * Mathf.Deg2Rad;
                float distance = i % 3 == 0 ? 28 : 18 + i % 4;
                var location = new Vector3(distance * Mathf.Sin(theta), -4.25f - (i % 4) * .95f,
                    3 + distance * Mathf.Cos(theta));
                var cloud = Object.Instantiate(bg.cloudModels[i % bg.cloudModels.Length], root);
                cloud.transform.position = location;
                cloud.transform.rotation = Quaternion.Euler(0, 17 + i * 51, 0);
                cloud.transform.localScale = new Vector3(.77f, .48f, .68f) * (1 + (i % 3) * .26f);
                foreach (var renderer in cloud.GetComponentsInChildren<Renderer>())
                {
                    renderer.sharedMaterial = mist;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                }
                clouds.Add(cloud.transform);
                cloudPositions.Add(location);
            }

            mask = new RenderTexture(128, 128, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
            { name = "Key shadow mask", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            mask.Create();
            owned.Add(mask);
            maskInk = Make(shadowShader, "Directional mask ink");
            softShadow = Make(shadowShader, "Tile shadow and extinction");
            softShadow.SetTexture("_Mask", mask);
            Vector3 ray = key.transform.forward;
            castSlope = new Vector3(ray.x / ray.y, 0, ray.z / ray.y);
            var preset = dream.GetEffectiveTilePresets()[dream.defaultTilePresetIndex];
            var dark = Jelly("Obsidian jelly", preset.darkTile);
            var pearl = Jelly("Milk jelly", preset.lightTile);

            for (int z = -2; z <= 9; z++)
            for (int x = -2; x <= 1; x++)
            {
                var go = Object.Instantiate(dream.softTileModel, root);
                var renderer = go.GetComponentInChildren<MeshRenderer>();
                renderer.sharedMaterial = ((x + z) & 1) == 0 ? dark : pearl;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                var overlay = new GameObject("Light on tile");
                overlay.transform.SetParent(renderer.transform, false);
                overlay.AddComponent<MeshFilter>().sharedMesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                var veil = overlay.AddComponent<MeshRenderer>();
                veil.sharedMaterial = softShadow;
                veil.shadowCastingMode = ShadowCastingMode.Off;
                veil.enabled = false;
                var position = new Vector3(x, -.30f, z);
                float dist = Vector2.Distance(new Vector2(x, z), new Vector2(LastTile.x, LastTile.z));
                tiles.Add(new Tile { root = go.transform, rest = position, veil = veil,
                    lightsOut = 6.72f - .117f * dist + .013f * x + .0045f * z });
            }

            var glow = Make(glowShader, "Gold light");
            var lineGo = Child("L move in gold leaf");
            line = lineGo.AddComponent<LineRenderer>();
            line.sharedMaterial = glow;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.alignment = LineAlignment.View;
            line.numCapVertices = 5;
            line.numCornerVertices = 5;
            line.widthMultiplier = .084f;
            line.positionCount = 3;
            line.useWorldSpace = true;

            var sparksGo = Child("Landing droplets");
            sparks = new Mesh { name = "Twelve airborne glints" };
            owned.Add(sparks);
            sparks.MarkDynamic();
            int[] indices = new int[12 * 6];
            for (int i = 0; i < 12; i++)
            {
                int j = i * 6, v = i * 4;
                indices[j] = v; indices[j+1] = v+1; indices[j+2] = v+2;
                indices[j+3] = v; indices[j+4] = v+2; indices[j+5] = v+3;
            }
            sparks.vertices = sparkVertices;
            sparks.triangles = indices;
            sparks.bounds = new Bounds(new Vector3(0, 1, 3), new Vector3(8, 6, 16));
            sparksGo.AddComponent<MeshFilter>().sharedMesh = sparks;
            var sparkRenderer = sparksGo.AddComponent<MeshRenderer>();
            var sparkMat = Make(glowShader, "Impact glints");
            sparkMat.SetFloat("_Ribbon", 0);
            sparkRenderer.sharedMaterial = sparkMat;
            sparkRenderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        GameObject Child(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            return go;
        }

        Material Make(Shader shader, string name)
        {
            var mat = new Material(shader) { name = name };
            owned.Add(mat);
            return mat;
        }

        Material Copy(Material source, string name)
        {
            var mat = new Material(source) { name = name };
            owned.Add(mat);
            return mat;
        }

        Material Jelly(string name, TileSurfaceStyle style)
        {
            var mat = Make(theme.jellyTileShader, name);
            mat.SetColor("_Color", style.baseColor);
            mat.SetColor("_SSSColor", style.sssColor);
            mat.SetColor("_RimColor", style.rimColor);
            mat.SetColor("_SpecColor", style.specColor);
            mat.SetFloat("_CenterAlpha", style.centerAlpha);
            mat.SetFloat("_EdgeAlpha", style.edgeAlpha);
            mat.SetFloat("_SSSStrength", style.sssStrength);
            mat.SetFloat("_Smoothness", style.smoothness);
            mat.SetFloat("_SpecStrength", style.specStrength);
            mat.SetFloat("_BroadSpecStrength", style.broadSpecStrength);
            mat.SetFloat("_RimStrength", style.rimStrength);
            mat.SetFloat("_EnvReflectStrength", style.envReflectStrength);
            return mat;
        }

        internal void Frame(float t, Vector3 foot, float height, float mono)
        {
            var day = 1 - Ease(5.48f, 6.86f, t);
            sky.SetFloat("_Day", day);
            sky.SetFloat("_Aspect", camera.aspect);
            var sun = camera.WorldToViewportPoint(new Vector3(-4.5f, 3.1f, 25));
            sky.SetVector("_Sun", new Vector4(sun.x, sun.y, sun.z > 0 ? 1 : 0, 0));
            float h = 150 * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f);
            skyQuad.localScale = new Vector3(h * camera.aspect * 1.002f, h * 1.002f, 1);
            mist.SetColor("_LitColor", litCloud * day);
            mist.SetColor("_MidColor", midCloud * day);
            mist.SetColor("_ShadowColor", darkCloud * day);
            mist.SetColor("_RimColor", rimCloud * day);
            mist.SetColor("_HorizonColor", midCloud * day);
            for (int i = 0; i < clouds.Count; i++)
            {
                if (clouds[i].gameObject.activeSelf != (day > 0)) clouds[i].gameObject.SetActive(day > 0);
                if (day > 0) clouds[i].position = cloudPositions[i] + Vector3.right * (t * (.037f + .012f * (i % 3)));
            }
            key.color = Color.Lerp(theme.sunlight, Color.white, mono);
            key.intensity = Mathf.Lerp(1.2f, .76f, mono);
            porcelain.SetColor("_Color", Color.Lerp(theme.knightBodyColor, Color.white, mono));
            gold.SetColor("_Color", Color.Lerp(theme.knightAccentColor, Color.white, mono));
            porcelain.SetColor("_EmissionColor", Color.white * (.06f * mono));
            gold.SetColor("_EmissionColor", Color.white * (.06f * mono));
            gold.SetFloat("_Metallic", .52f * (1 - mono));
            Color rim = Color.Lerp(theme.knightRimColor, Color.white, mono);
            porcelain.SetColor("_RimColor", rim);
            gold.SetColor("_RimColor", rim);
            porcelain.SetFloat("_RimStrength", .42f + .55f * mono);
            gold.SetFloat("_RimStrength", .62f + .35f * mono);

            // Project the animated mesh along the key rays. One 128px mask serves every receiver,
            // including builds whose gameplay URP asset strips the built-in shadow variants.
            var centre = foot - castSlope * (height + .55f);
            var projection = new Vector4(castSlope.x, castSlope.z, centre.x, centre.z);
            if (t < 7)
            {
                maskInk.SetVector("_Projection", projection);
                softShadow.SetVector("_Projection", projection);
                maskPass.Clear();
                maskPass.SetRenderTarget(mask);
                maskPass.ClearRenderTarget(false, true, Color.clear);
                for (int n = 0; n < knightMeshes.Length; n++)
                    for (int s = 0; s < submeshCounts[n]; s++)
                        maskPass.DrawRenderer(knightMeshes[n], maskInk, s, 0);
                Graphics.ExecuteCommandBuffer(maskPass);
            }
            foreach (var tile in tiles)
            {
                float gone = Ease(tile.lightsOut, tile.lightsOut + .24f, t);
                if (tile.root.gameObject.activeSelf != (gone < 1)) tile.root.gameObject.SetActive(gone < 1);
                if (gone >= 1) continue;
                Vector3 p = tile.rest;
                float bounce = Wave(t - FirstContact, p, FirstTile) + Wave(t - SecondContact, p, SecondTile)
                    + Wave(t - LastContact, p, LastTile);
                tile.root.position = p - Vector3.up * (.08f * bounce + .21f * gone);
                tile.root.localScale = new Vector3(.965f + .025f * bounce, 1 - .14f * bounce, .965f + .025f * bounce);
                var dx = p.x - centre.x;
                var dz = p.z - centre.z;
                tile.veil.enabled = gone > 0 || (Mathf.Abs(dx) < 1.7f && Mathf.Abs(dz) < 1.7f);
                if (tile.veil.enabled)
                {
                    tileState.SetFloat("_Extinction", gone);
                    tile.veil.SetPropertyBlock(tileState);
                }
            }

            Vector3 a = SecondTile + Vector3.up * .028f;
            Vector3 b = a + Vector3.forward * 2;
            line.enabled = t > 3.08f && t < 5.28f;
            if (line.enabled)
            {
                // Draw the footprint ahead of the suspended piece so the complete right angle reads at the apex.
                float ink = Ease(3.08f, 3.91f, t);
                line.SetPosition(0, a);
                line.SetPosition(1, Vector3.Lerp(a, b, Mathf.Clamp01(ink * 1.5f)));
                line.SetPosition(2, line.GetPosition(1) + Vector3.right * Mathf.Clamp01(3 * ink - 2));
                Color light = new Color(1, .76f, .32f, 1 - Ease(4.61f, 5.28f, t));
                line.startColor = line.endColor = light;
            }

            float age = t - FirstContact;
            Vector3 hit = FirstTile;
            if (t >= SecondContact) { age = t - SecondContact; hit = SecondTile; }
            if (t >= LastContact) { age = t - LastContact; hit = LastTile; }
            DrawSparks(hit, age);
        }

        static float Wave(float t, Vector3 p, Vector3 hit)
        {
            float distance = new Vector2(p.x - hit.x, p.z - hit.z).magnitude;
            return distance > 2 ? 0 : Impact(t - distance * .06f) / (1 + 3 * distance);
        }

        void DrawSparks(Vector3 hit, float age)
        {
            bool visible = age >= 0 && age < .53f;
            if (!visible && sparkColors[0].a == 0) return;
            for (int i = 0; i < 12; i++)
            {
                float angle = i * 2.39996f;
                var dir = new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle));
                float vertical = 1.4f + .44f * (i % 4);
                var pt = hit + dir * (.18f + age * (.62f + .21f * (i % 3)));
                pt.y = .06f + age * vertical - 4.9f * age * age;
                float size = visible ? .022f * (1 - age / .53f) : 0;
                Vector3 up = camera.transform.up * size * 1.65f, right = camera.transform.right * size * .69f;
                int v = i * 4;
                sparkVertices[v] = pt + up; sparkVertices[v+1] = pt + right;
                sparkVertices[v+2] = pt - up; sparkVertices[v+3] = pt - right;
                var col = new Color(1, .83f, .47f, visible ? 1 : 0);
                for (int j = 0; j < 4; j++) sparkColors[v+j] = col;
            }
            sparks.vertices = sparkVertices;
            sparks.colors = sparkColors;
        }

        internal void Dispose()
        {
            maskPass.Release();
            mask.Release();
            foreach (var asset in owned) Object.Destroy(asset);
        }
    }
}
