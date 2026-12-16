using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Game.Systems
{
    [Serializable]
    public sealed class SaveFile
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;
        public string savedAt;
        public string reason;
        public float playSeconds;
        public List<Milestone> milestones = new List<Milestone>();
        public string game;
    }

    public static class SaveStore
    {
        public const string PathArg = "-savePath";
        public const string LegacyPathArg = "-saveFile";
        static readonly string[] AutoRunArgs = { "-m1Autoplay", "-m1SaveTest", "-m1Smoke", "-m0Smoke", "-uiPreview" };
        public const string DisableArg = "-noSave";
        public const string DefaultFileName = "save.json";

        static string overridePath;

        public static event Action<SaveFile> Saved;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            overridePath = null;
            EnabledOverride = null;
            Saved = null;
        }

        public static bool? EnabledOverride { get; set; }

        public static bool Enabled
        {
            get
            {
                if (EnabledOverride.HasValue) return EnabledOverride.Value;
                var args = Environment.GetCommandLineArgs();
                if (Array.IndexOf(args, DisableArg) >= 0) return false;
                if (!string.IsNullOrEmpty(overridePath) || ArgPath(args) != null) return true;
                foreach (var autoRun in AutoRunArgs)
                {
                    if (Array.IndexOf(args, autoRun) >= 0) return false;
                }
                return true;
            }
        }

        static string ArgPath(string[] args)
        {
            foreach (var name in new[] { PathArg, LegacyPathArg })
            {
                var index = Array.IndexOf(args, name);
                if (index >= 0 && index + 1 < args.Length) return Path.GetFullPath(args[index + 1]);
            }
            return null;
        }

        public static string FilePath
        {
            get
            {
                if (!string.IsNullOrEmpty(overridePath)) return overridePath;
                var fromArgs = ArgPath(Environment.GetCommandLineArgs());
                if (fromArgs != null) return fromArgs;
                return Path.Combine(Application.persistentDataPath, DefaultFileName);
            }
            set => overridePath = value;
        }

        public static bool Exists => Enabled && File.Exists(FilePath);

        public static SaveFile Load()
        {
            if (!Exists) return null;
            try
            {
                var file = JsonUtility.FromJson<SaveFile>(File.ReadAllText(FilePath));
                if (file == null || file.version != SaveFile.CurrentVersion)
                {
                    Debug.LogWarning($"[SaveStore] ignored save version {(file != null ? file.version : -1)} at {FilePath}");
                    return null;
                }
                return file;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SaveStore] load failed {FilePath}: {e.Message}");
                return null;
            }
        }

        public static bool Write(string gameJson, string reason)
        {
            if (!Enabled) return false;
            var file = new SaveFile
            {
                savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                reason = reason,
                playSeconds = PlayClock.Seconds,
                milestones = new List<Milestone>(PlayClock.Milestones),
                game = gameJson
            };
            var path = FilePath;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var temp = path + ".tmp";
                File.WriteAllText(temp, JsonUtility.ToJson(file, true));
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveStore] write failed {path}: {e.Message}");
                return false;
            }
            Debug.Log($"[SaveStore] saved ({reason}) {PlayClock.Format(file.playSeconds)} {path}");
            Saved?.Invoke(file);
            return true;
        }

        public static void Delete()
        {
            if (!Enabled) return;
            var path = FilePath;
            if (File.Exists(path)) File.Delete(path);
            Debug.Log($"[SaveStore] deleted {path}");
        }
    }
}
