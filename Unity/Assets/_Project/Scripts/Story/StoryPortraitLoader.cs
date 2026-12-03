using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Horse.Core;
using UnityEngine;

namespace Horse.Gameplay.Story
{
    /// <summary>
    /// Загрузчик портретов из Art/DiceHeroes/Portraits (синхронизированных в Resources/StoryPortraits
    /// для сборки Windows .exe). Работает без com.unity.modules.imageconversion, кэширует Sprite по ключу
    /// и даёт процедурный D20-фолбэк при отсутствии файла.
    /// </summary>
    public static class StoryPortraitLoader
    {
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<Texture2D> RuntimeTextures = new List<Texture2D>();
        private static MethodInfo _loadImageMethod;
        private static bool _loadImageResolved;

        public static Sprite Load(string portraitId, HeroClass fallbackHero = HeroClass.Fighter)
        {
            string key = string.IsNullOrWhiteSpace(portraitId) ? HeroCatalog.PortraitId(fallbackHero) : portraitId.Trim();
            if (Cache.TryGetValue(key, out Sprite cached) && cached != null)
                return cached;

            // 1. Встроенные Resources/StoryPortraits/{key} (работает в Windows .exe и в редакторе)
            Sprite resSprite = Resources.Load<Sprite>("StoryPortraits/" + key);
            if (resSprite != null)
            {
                Cache[key] = resSprite;
                return resSprite;
            }
            Texture2D resTex = Resources.Load<Texture2D>("StoryPortraits/" + key);
            if (resTex != null)
            {
                Sprite sp = CreateSprite(resTex);
                Cache[key] = sp;
                return sp;
            }

            // 2. Опциональное чтение с диска из Art/DiceHeroes/Portraits/{key}.png (если доступен модуль ImageConversion)
            Texture2D diskTex = TryLoadFromDisk(key);
            if (diskTex != null)
            {
                Sprite sp = CreateSprite(diskTex);
                Cache[key] = sp;
                return sp;
            }

            // 3. Попытка загрузить D20 как нейтральный портрет
            if (!string.Equals(key, "D20", StringComparison.OrdinalIgnoreCase))
            {
                Sprite d20Sp = Resources.Load<Sprite>("StoryPortraits/D20");
                if (d20Sp != null)
                {
                    Cache[key] = d20Sp;
                    return d20Sp;
                }
                Texture2D d20Tex = Resources.Load<Texture2D>("StoryPortraits/D20") ?? TryLoadFromDisk("D20");
                if (d20Tex != null)
                {
                    Sprite sp = CreateSprite(d20Tex);
                    Cache[key] = sp;
                    return sp;
                }
            }

            // 4. Процедурный D20-медальон (гарантия отсутствия пустых квадратов)
            Color accent = HeroCatalog.TryParse(key, out HeroClass parsed)
                ? StoryUiStyle.HeroAccentColor(parsed)
                : StoryUiStyle.HeroAccentColor(fallbackHero);
            Texture2D proc = BuildFallbackPortrait(192, accent);
            RuntimeTextures.Add(proc);
            Sprite fallbackSprite = CreateSprite(proc);
            Cache[key] = fallbackSprite;
            return fallbackSprite;
        }

        public static Sprite LoadForHero(HeroClass hero) => Load(HeroCatalog.PortraitId(hero), hero);

        public static void ClearCache()
        {
            Cache.Clear();
            for (int i = 0; i < RuntimeTextures.Count; i++)
            {
                if (RuntimeTextures[i] != null)
                    UnityEngine.Object.Destroy(RuntimeTextures[i]);
            }
            RuntimeTextures.Clear();
        }

        private static Sprite CreateSprite(Texture2D tex)
        {
            return Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }

        private static MethodInfo ResolveLoadImageMethod()
        {
            if (!_loadImageResolved)
            {
                _loadImageResolved = true;
                Type icType = Type.GetType("UnityEngine.ImageConversion, UnityEngine.ImageConversionModule");
                if (icType != null)
                    _loadImageMethod = icType.GetMethod("LoadImage", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(Texture2D), typeof(byte[]) }, null);
            }
            return _loadImageMethod;
        }

        private static Texture2D TryLoadFromDisk(string key)
        {
            MethodInfo loadImage = ResolveLoadImageMethod();
            if (loadImage == null) return null;

            string fileName = key + ".png";
            string[] candidates =
            {
                Path.Combine(Application.streamingAssetsPath, "Portraits", fileName),
                ResolveRepoArtPortraitPath(fileName),
            };

            for (int i = 0; i < candidates.Length; i++)
            {
                string path = candidates[i];
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) continue;
                try
                {
                    byte[] bytes = File.ReadAllBytes(path);
                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                    {
                        name = "Portrait_" + key,
                        filterMode = FilterMode.Bilinear,
                        wrapMode = TextureWrapMode.Clamp,
                    };
                    if (loadImage.Invoke(null, new object[] { tex, bytes }) is bool ok && ok)
                    {
                        RuntimeTextures.Add(tex);
                        return tex;
                    }
                    UnityEngine.Object.Destroy(tex);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("StoryPortraitLoader: failed to load " + path + ": " + ex.Message);
                }
            }
            return null;
        }

        private static string ResolveRepoArtPortraitPath(string fileName)
        {
            try
            {
                // Application.dataPath = <repo>/Unity/Assets → два уровня вверх = <repo>
                DirectoryInfo assetsDir = new DirectoryInfo(Application.dataPath);
                DirectoryInfo unityDir = assetsDir.Parent;
                DirectoryInfo repoDir = unityDir != null ? unityDir.Parent : null;
                if (repoDir != null)
                    return Path.Combine(repoDir.FullName, "Art", "DiceHeroes", "Portraits", fileName);
            }
            catch
            {
                // Игнорируем на платформах с ограниченным доступом к родительским каталогам
            }
            return null;
        }

        private static Texture2D BuildFallbackPortrait(int size, Color accent)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "FallbackDicePortrait",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            var pixels = new Color32[size * size];
            float inv = 2f / size;
            Color darkCore = Color.Lerp(StoryUiStyle.CardInnerBg, Color.black, 0.3f);

            for (int y = 0; y < size; y++)
            {
                float py = (y + 0.5f) * inv - 1f;
                for (int x = 0; x < size; x++)
                {
                    float px = (x + 0.5f) * inv - 1f;
                    // Шестиугольный силуэт грани D20
                    float ax = Mathf.Abs(px);
                    float ay = Mathf.Abs(py);
                    float hex = Mathf.Max(ay, ax * 0.8660254f + ay * 0.5f);
                    if (hex > 0.86f)
                    {
                        pixels[y * size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }
                    bool rim = hex > 0.76f;
                    float glow = Mathf.Clamp01(1f - hex * 0.9f);
                    Color c = rim ? accent : Color.Lerp(darkCore, accent, glow * 0.45f);
                    c.a = 1f;
                    pixels[y * size + x] = c;
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }
    }
}
