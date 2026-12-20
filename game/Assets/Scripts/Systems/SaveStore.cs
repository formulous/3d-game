using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace Game.Systems
{
    [Serializable]
    public sealed class SaveFile
    {
        public const int CurrentVersion = 2;

        public int version = CurrentVersion;
        public string kind;
        public string savedAt;
        public string reason;
        public float playSeconds;
        public List<Milestone> milestones = new List<Milestone>();
        public string game;
        public string world;
        public int worldBytes;
        public string seen;
    }

    public static class SaveStore
    {
        public const string PathArg = "-savePath";
        public const string LegacyPathArg = "-saveFile";
        static readonly string[] AutoRunArgs = { "-m1Autoplay", "-m1SaveTest", "-m1Smoke", "-m0Smoke", "-uiPreview", "-ugAutoplay", "-ugSaveTest", "-ugSmoke", "-ugShowcase", "-ugTour" };
        public const string DisableArg = "-noSave";
        public const string DefaultFileName = "save.json";

        static string overridePath;

        public static event Action<SaveFile> Saved;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            overridePath = null;
            EnabledOverride = null;
            Kind = null;
            Saved = null;
        }

        public static bool? EnabledOverride { get; set; }
        public static string Kind { get; set; }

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

        public static int LastIgnoredVersion { get; private set; }
        public static float LastIgnoredPlaySeconds { get; private set; }

        public static SaveFile Load()
        {
            LastIgnoredVersion = 0;
            LastIgnoredPlaySeconds = 0f;
            if (!Exists) return null;
            try
            {
                var file = JsonUtility.FromJson<SaveFile>(File.ReadAllText(FilePath));
                if (file == null || file.version != SaveFile.CurrentVersion)
                {
                    LastIgnoredVersion = file != null ? Math.Max(1, file.version) : 1;
                    LastIgnoredPlaySeconds = file != null ? file.playSeconds : 0f;
                    Debug.LogWarning($"[SaveStore] ignored save version {(file != null ? file.version : -1)} at {FilePath}");
                    return null;
                }
                if (!string.IsNullOrEmpty(Kind) && file.kind != Kind)
                {
                    Debug.LogWarning($"[SaveStore] ignored save kind '{file.kind}' (want '{Kind}') at {FilePath}");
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

        public static float WarmupMs { get; private set; }

        public static void Warmup()
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                var sample = new byte[512];
                for (var i = 0; i < sample.Length; i++) sample[i] = (byte)(i & 3);
                var packed = Pack(sample);
                Unpack(packed);
                var file = new SaveFile { kind = Kind, savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), reason = "warmup", milestones = new List<Milestone>(), game = "{}", world = packed, worldBytes = sample.Length, seen = packed };
                var dir = Path.Combine(Application.temporaryCachePath, "save-warmup");
                Directory.CreateDirectory(dir);
                var target = Path.Combine(dir, "warmup.json");
                var temp = target + ".tmp";
                File.WriteAllText(temp, JsonUtility.ToJson(file, true));
                if (File.Exists(target)) File.Replace(temp, target, null);
                else File.Move(temp, target);
                _ = new FileInfo(target).Length;
                File.Delete(target);
                JsonUtility.FromJson<SaveFile>(JsonUtility.ToJson(file));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SaveStore] warmup failed: " + e.Message);
            }
            WarmupMs = (float)watch.Elapsed.TotalMilliseconds;
        }

        public static float LastWriteMs { get; private set; }
        public static long LastFileBytes { get; private set; }

        public static string Pack(byte[] data)
        {
            if (data == null || data.Length == 0) return "";
            using (var output = new MemoryStream())
            {
                using (var gzip = new GZipStream(output, System.IO.Compression.CompressionLevel.Fastest))
                {
                    gzip.Write(data, 0, data.Length);
                }
                return Convert.ToBase64String(output.ToArray());
            }
        }

        public static byte[] Unpack(string packed)
        {
            if (string.IsNullOrEmpty(packed)) return null;
            using (var input = new MemoryStream(Convert.FromBase64String(packed)))
            using (var gzip = new GZipStream(input, CompressionMode.Decompress))
            using (var output = new MemoryStream())
            {
                gzip.CopyTo(output);
                return output.ToArray();
            }
        }

        public static byte[] WorldOf(SaveFile file)
        {
            if (file == null) return null;
            try
            {
                return Unpack(file.world);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SaveStore] world unpack failed: {e.Message}");
                return null;
            }
        }

        public static bool Write(string gameJson, string reason)
        {
            return Write(gameJson, null, reason);
        }

        public static bool Write(string gameJson, byte[] world, string reason)
        {
            return Write(gameJson, world, null, reason);
        }

        public static byte[] SeenOf(SaveFile file)
        {
            if (file == null || string.IsNullOrEmpty(file.seen)) return null;
            try
            {
                return Unpack(file.seen);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SaveStore] seen unpack failed: " + e.Message);
                return null;
            }
        }

        public static bool Write(string gameJson, byte[] world, byte[] seen, string reason)
        {
            if (!Enabled) return false;
            var started = System.Diagnostics.Stopwatch.StartNew();
            var file = new SaveFile
            {
                kind = Kind,
                savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                reason = reason,
                playSeconds = PlayClock.Seconds,
                milestones = new List<Milestone>(PlayClock.Milestones),
                game = gameJson,
                world = Pack(world),
                worldBytes = world != null ? world.Length : 0,
                seen = seen != null ? Pack(seen) : null
            };
            var path = FilePath;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var temp = path + ".tmp";
                File.WriteAllText(temp, JsonUtility.ToJson(file, true));
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
                LastFileBytes = new FileInfo(path).Length;
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveStore] write failed {path}: {e.Message}");
                return false;
            }
            LastWriteMs = (float)started.Elapsed.TotalMilliseconds;
            Debug.Log($"[SaveStore] saved ({reason}) {PlayClock.Format(file.playSeconds)} world {file.worldBytes}B file {LastFileBytes}B {LastWriteMs:0.0}ms {path}");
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
