using System;
using System.Linq;
using Game.Gameplay;
using Game.Systems;
using UnityEngine;

namespace Game.App
{
    [DefaultExecutionOrder(-32000)]
    public sealed class UgFrameProbe : MonoBehaviour
    {
        public const string Arg = "-frameProbe";
        public const string MineArg = "-frameProbeMine";
        public float SpikeMs = 33f;
        public const float SummarySeconds = 30f;

        public static bool Active => Array.IndexOf(Environment.GetCommandLineArgs(), Arg) >= 0;

        float updateStart;
        float scriptMs;
        int lastGc;
        int lastViews;
        int frames;
        int spikes;
        float worst;
        float nextSummary;
        int lastSaveFrame = -1;
        int lastGcFrame = -100;
        long allocStart;
        long allocFrame;
        long allocWindow;
        long allocMax;
        float nextStrike;
        float nextCollect;
        int mineCx = int.MinValue;
        int mineCz;
        bool mine;
        float mineMs;
        readonly FrameTiming[] timings = new FrameTiming[1];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            GameBootstrap.Initialized -= OnBoot;
            GameBootstrap.Initialized += OnBoot;
        }

        static void OnBoot(GameBootstrap bootstrap)
        {
            if (!Active || bootstrap.GetComponent<UgFrameProbe>() != null) return;
            bootstrap.gameObject.AddComponent<UgFrameProbe>();
            bootstrap.gameObject.AddComponent<UgFrameProbeLate>();
        }

        void OnEnable()
        {
            SaveStore.Saved += OnSaved;
            lastGc = GC.CollectionCount(0);
            mine = Array.IndexOf(Environment.GetCommandLineArgs(), MineArg) >= 0;
            var args = Environment.GetCommandLineArgs();
            var vi = Array.IndexOf(args, "-frameProbeVsync");
            if (vi >= 0 && vi + 1 < args.Length && int.TryParse(args[vi + 1], out var vs)) QualitySettings.vSyncCount = vs;
            var ti = Array.IndexOf(args, "-frameProbeTarget");
            if (ti >= 0 && ti + 1 < args.Length && int.TryParse(args[ti + 1], out var tf)) Application.targetFrameRate = tf;
            Debug.Log($"[FrameProbe] vsync={QualitySettings.vSyncCount} target={Application.targetFrameRate} refresh={Screen.currentResolution.refreshRateRatio.value:0.00}");
            if (Array.IndexOf(args, "-frameProbeUncapped") >= 0)
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
                SpikeMs = 12f;
            }
            nextSummary = Time.realtimeSinceStartup + SummarySeconds;
        }

        void OnDisable()
        {
            SaveStore.Saved -= OnSaved;
        }

        void OnSaved(SaveFile file)
        {
            lastSaveFrame = Time.frameCount;
        }

        void Update()
        {
            var dt = Time.unscaledDeltaTime * 1000f;
            FrameTimingManager.CaptureFrameTimings();
            var timing = FrameTimingManager.GetLatestTimings(1, timings) > 0 ? timings[0] : default;
            var game = UgGame.Instance;
            var views = game != null && game.Field != null ? game.Field.ViewCount : 0;
            var gc = GC.CollectionCount(0);
            if (gc != lastGc) lastGcFrame = Time.frameCount;
            allocWindow += allocFrame;
            if (allocFrame > allocMax) allocMax = allocFrame;
            if (Time.frameCount > 5)
            {
                frames++;
                if (dt > worst) worst = dt;
                if (dt > SpikeMs)
                {
                    spikes++;
                    var pos = game != null ? game.Player.Position : Vector3.zero;
                    var area = game != null && game.CurrentArea != null ? game.CurrentArea.id : "-";
                    Debug.Log($"[FrameProbe] spike f={Time.frameCount} t={Time.realtimeSinceStartup:0.0} dt={dt:0.0}ms script={scriptMs:0.0}ms mine={mineMs:0.0}ms main={timing.cpuMainThreadFrameTime:0.0} render={timing.cpuRenderThreadFrameTime:0.0} gpu={timing.gpuFrameTime:0.0} wait={timing.cpuMainThreadPresentWaitTime:0.0} gcAgo={Time.frameCount - lastGcFrame} alloc={allocFrame / 1024}KB views={lastViews}->{views} area={area} pos=({pos.x:0},{pos.y:0},{pos.z:0}) save={(lastSaveFrame >= Time.frameCount - 1 ? "yes" : "no")}");
                }
            }
            lastGc = gc;
            lastViews = views;
            if (Time.realtimeSinceStartup >= nextSummary)
            {
                Debug.Log($"[FrameProbe] summary frames={frames} spikes={spikes} worst={worst:0.0}ms gcTotal={gc} alloc={allocWindow / 1024 / SummarySeconds:0}KB/s maxFrame={allocMax / 1024}KB");
                allocWindow = 0;
                allocMax = 0;
                nextSummary = Time.realtimeSinceStartup + SummarySeconds;
            }
            updateStart = Time.realtimeSinceStartup;
            if (mine && game != null)
            {
                Mine(game);
                mineMs = (Time.realtimeSinceStartup - updateStart) * 1000f;
            }
            allocStart = GC.GetAllocatedBytesForCurrentThread();
        }

        public void EndScripts()
        {
            scriptMs = (Time.realtimeSinceStartup - updateStart) * 1000f;
            allocFrame = GC.GetAllocatedBytesForCurrentThread() - allocStart;
        }

        void Mine(UgGame game)
        {
            if (mineCx == int.MinValue)
            {
                var room = game.World.startRoom;
                mineCx = room.xMin + room.width / 2;
                mineCz = room.yMin + room.height / 2;
            }
            var now = Time.time;
            if (now >= nextCollect)
            {
                game.Hooks.CollectAll();
                nextCollect = now + 2f;
            }
            if (now < nextStrike) return;
            nextStrike = now + 0.3f;
            var here = game.Player.Position;
            var grade = game.Progress.CurrentTool.grade;
            var target = game.Field.Chunks.Where(c => !c.IsBroken && c.HasView && c.mineral.hardness <= grade && (c.Position - here).sqrMagnitude < 9f).OrderBy(c => (c.Position - here).sqrMagnitude).FirstOrDefault();
            if (target != null)
            {
                game.Player.LookAt(target.Position);
                game.Hooks.Strike(target);
                return;
            }
            var next = mineCx - 1;
            if (next < 1) return;
            game.Hooks.Dig(new Vector3Int(mineCx, 0, mineCz), new Vector3Int(next, 0, mineCz));
            mineCx = next;
            game.Player.Teleport(game.StandPoint(mineCx, game.StandY(mineCx, mineCz, game.World.zoneFloor + 1), mineCz), 270f, 0f);
        }
    }

    [DefaultExecutionOrder(32000)]
    public sealed class UgFrameProbeLate : MonoBehaviour
    {
        UgFrameProbe probe;

        void Awake()
        {
            probe = GetComponent<UgFrameProbe>();
        }

        void LateUpdate()
        {
            if (probe != null) probe.EndScripts();
        }
    }
}
