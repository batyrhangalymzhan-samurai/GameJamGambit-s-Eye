using System;
using System.IO;
using Horse.Core;
using UnityEngine;

namespace Horse.Gameplay.Story
{
    /// <summary>
    /// Загрузка глав Story/*.json (из StreamingAssets/Story при наличии, иначе из Resources/Story)
    /// и атомарное сохранение/чтение StoryState в JSON через MiniJson (Horse.Core).
    /// </summary>
    public static class StoryCatalogLoader
    {
        public const string DefaultExampleChapterId = "example_chapter";

        /// <summary>Загружает и валидирует главу Story/{chapterId}.json.</summary>
        public static StoryChapter LoadChapter(string chapterId)
        {
            if (string.IsNullOrWhiteSpace(chapterId))
                throw new ArgumentException("Пустой chapterId", nameof(chapterId));

            string cleanId = chapterId.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
                ? chapterId.Substring(0, chapterId.Length - 5)
                : chapterId.Trim();

            // 1. Внешний файл в StreamingAssets/Story/{id}.json (удобно Роли 5 для быстрой правки текста)
            string streamingPath = Path.Combine(Application.streamingAssetsPath, "Story", cleanId + ".json");
            if (File.Exists(streamingPath))
            {
                string externalJson = File.ReadAllText(streamingPath);
                return StoryChapter.FromJson(externalJson);
            }

            // 2. Встроенный TextAsset в Resources/Story/{id} (входит в Windows .exe автоматически)
            TextAsset asset = Resources.Load<TextAsset>("Story/" + cleanId);
            if (asset != null && !string.IsNullOrWhiteSpace(asset.text))
                return StoryChapter.FromJson(asset.text);

            throw new FileNotFoundException("Глава сюжета не найдена ни в StreamingAssets/Story, ни в Resources/Story: " + cleanId);
        }

        public static bool TryLoadChapter(string chapterId, out StoryChapter chapter, out string error)
        {
            chapter = null;
            error = string.Empty;
            try
            {
                chapter = LoadChapter(chapterId);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }
    }

    /// <summary>Атомарное локальное сохранение StoryState на диск (по образцу ProgressStore).</summary>
    public sealed class StorySaveStore
    {
        private readonly string _path;
        public StoryState Data { get; private set; }

        public StorySaveStore(string directory = null, string fileName = "story-state.json")
        {
            string dir = string.IsNullOrEmpty(directory) ? Application.persistentDataPath : directory;
            _path = Path.Combine(dir, fileName);
            Data = Load();
        }

        public void Replace(StoryState state, bool saveNow = true)
        {
            Data = state ?? new StoryState();
            if (saveNow) Save();
        }

        public void Save()
        {
            try
            {
                string dir = Path.GetDirectoryName(_path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                string tmp = _path + ".tmp";
                File.WriteAllText(tmp, Data.ToJson(pretty: true));
                if (File.Exists(_path)) File.Replace(tmp, _path, null);
                else File.Move(tmp, _path);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("StorySaveStore: save failed: " + ex.Message);
            }
        }

        private StoryState Load()
        {
            try
            {
                if (File.Exists(_path))
                    return StoryState.FromJson(File.ReadAllText(_path));
            }
            catch (Exception ex)
            {
                Debug.LogWarning("StorySaveStore: load failed, creating fresh StoryState: " + ex.Message);
            }
            return new StoryState();
        }
    }
}
