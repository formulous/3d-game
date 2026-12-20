using System;
using System.Linq;
using Game.Gameplay;
using Game.Systems;
using Unity.Profiling;
using UnityEngine;

namespace Game.App
{
    [DefaultExecutionOrder(-32000)]
    public sealed class UgFrameProbe : MonoBehaviour
    {
        public const string Arg = "-frameProbe";
        public const string MineArg = "-frameProbeMine";
        public const string CollapseArg = "-frameProbeCollapse";
        public const string BigArg = "-frameProbeBig";
        public const string ZonesArg = "-frameProbeZones";
        public const float StageSeconds = 8f;
        bool zonesMode;
        bool zonesStarted;
        bool big;
        int collapseMax;
        float bigWorst;
        int bigCount;
        public const int CollapseFrames = 6;
        bool collapseMode;
        bool collapseReady;
        int collapses;
        int afterCollapse = -1;
        int lastCollapseCount;
        float collapseWorst;
        float nextCollapseStrike;
        bool collapseHooked;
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
        ProfilerRecorder gcAllocRecorder;
        ProfilerRecorder gcUsedRecorder;
        ProfilerRecorder gcReservedRecorder;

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
            gcAllocRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            gcUsedRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Used Memory");
            gcReservedRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Reserved Memory");
            lastGc = GC.CollectionCount(0);
            mine = Array.IndexOf(Environment.GetCommandLineArgs(), MineArg) >= 0;
            big = Array.IndexOf(Environment.GetCommandLineArgs(), BigArg) >= 0;
            collapseMode = big || Array.IndexOf(Environment.GetCommandLineArgs(), CollapseArg) >= 0;
            zonesMode = Array.IndexOf(Environment.GetCommandLineArgs(), ZonesArg) >= 0;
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
            gcAllocRecorder.Dispose();
            gcUsedRecorder.Dispose();
            gcReservedRecorder.Dispose();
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
            if (gcAllocRecorder.Valid) allocFrame = gcAllocRecorder.LastValue;
            allocWindow += allocFrame;
            if (allocFrame > allocMax) allocMax = allocFrame;
            if (Time.frameCount > 5)
            {
                frames++;
                if (dt > worst) worst = dt;
                if (afterCollapse >= 0 && afterCollapse < CollapseFrames)
                {
                    if (dt > collapseWorst) collapseWorst = dt;
                    if (lastCollapseCount >= 20 && dt > bigWorst) bigWorst = dt;
                    Debug.Log($"[FrameProbe] collapse#{collapses} +{afterCollapse} n={lastCollapseCount} dt={dt:0.0}ms script={scriptMs:0.0}ms main={timing.cpuMainThreadFrameTime:0.0} render={timing.cpuRenderThreadFrameTime:0.0} gpu={timing.gpuFrameTime:0.0} gcAgo={Time.frameCount - lastGcFrame} alloc={allocFrame / 1024}KB gcFrame={gcAllocRecorder.LastValue / 1024}KB app={UgApp.LastUpdateMs:0.0}ms views={lastViews}->{views}");
                    afterCollapse++;
                }
                if (dt > SpikeMs)
                {
                    spikes++;
                    var pos = game != null ? game.Player.Position : Vector3.zero;
                    var area = game != null && game.CurrentArea != null ? game.CurrentArea.id : "-";
                    Debug.Log($"[FrameProbe] spike f={Time.frameCount} t={Time.realtimeSinceStartup:0.0} dt={dt:0.0}ms script={scriptMs:0.0}ms mine={mineMs:0.0}ms main={timing.cpuMainThreadFrameTime:0.0} render={timing.cpuRenderThreadFrameTime:0.0} gpu={timing.gpuFrameTime:0.0} wait={timing.cpuMainThreadPresentWaitTime:0.0} gcAgo={Time.frameCount - lastGcFrame} alloc={allocFrame / 1024}KB gcFrame={gcAllocRecorder.LastValue / 1024}KB heap={gcUsedRecorder.LastValue / 1048576}/{gcReservedRecorder.LastValue / 1048576}MB app={UgApp.LastUpdateMs:0.0}ms views={lastViews}->{views} area={area} pos=({pos.x:0},{pos.y:0},{pos.z:0}) save={(lastSaveFrame >= Time.frameCount - 1 ? "yes" : "no")}");
                }
            }
            lastGc = gc;
            lastViews = views;
            if (Time.realtimeSinceStartup >= nextSummary)
            {
                Debug.Log($"[FrameProbe] summary frames={frames} spikes={spikes} worst={worst:0.0}ms gcTotal={gc} alloc={allocWindow / 1024 / SummarySeconds:0}KB/s maxFrame={allocMax / 1024}KB heap={gcUsedRecorder.LastValue / 1048576}/{gcReservedRecorder.LastValue / 1048576}MB");
                allocWindow = 0;
                allocMax = 0;
                nextSummary = Time.realtimeSinceStartup + SummarySeconds;
            }
            updateStart = Time.realtimeSinceStartup;
            if (collapseMode && game != null) TickCollapse(game);
            if (zonesMode && game != null && !zonesStarted)
            {
                zonesStarted = true;
                StartCoroutine(Zones(game));
            }
            if (stageName != null)
            {
                stageFrames++;
                stageTotal += dt;
                if (dt > stageWorst) stageWorst = dt;
                if (dt > 16.9f) stageOver++;
            }
            if (mine && game != null)
            {
                Mine(game);
                mineMs = (Time.realtimeSinceStartup - updateStart) * 1000f;
            }
            allocStart = GC.GetAllocatedBytesForCurrentThread();
        }

        string stageName;
        int stageFrames;
        int stageOver;
        float stageTotal;
        float stageWorst;

        System.Collections.IEnumerator Stage(UgGame game, string name, float yawSpeed)
        {
            for (var i = 0; i < 20; i++) yield return null;
            stageName = name;
            stageFrames = 0;
            stageOver = 0;
            stageTotal = 0f;
            stageWorst = 0f;
            var end = Time.realtimeSinceStartup + StageSeconds;
            var yaw = game.Player.Yaw;
            var camera = game.Player.Camera;
            var sdi = Array.IndexOf(Environment.GetCommandLineArgs(), "-frameProbeShadow");
            if (sdi >= 0 && UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp && float.TryParse(Environment.GetCommandLineArgs()[sdi + 1], out var sd)) urp.shadowDistance = sd;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-frameProbeNoPost") >= 0 && camera != null)
            {
                var data = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(camera);
                data.renderPostProcessing = false;
            }
            var resArgs = Environment.GetCommandLineArgs();
            var ri = Array.IndexOf(resArgs, "-frameProbeRes");
            int rw = 1920, rh = 1080;
            if (ri >= 0 && ri + 2 < resArgs.Length) { int.TryParse(resArgs[ri + 1], out rw); int.TryParse(resArgs[ri + 2], out rh); }
            var rt = Application.isBatchMode ? new RenderTexture(rw, rh, 24, RenderTextureFormat.DefaultHDR) : null;
            var pixel = rt != null ? new Texture2D(1, 1, TextureFormat.RGBAHalf, false) : null;
            var watch = new System.Diagnostics.Stopwatch();
            var renders = 0;
            var renderTotal = 0.0;
            var renderWorst = 0.0;
            var renderOver = 0;
            while (Time.realtimeSinceStartup < end)
            {
                yaw += yawSpeed * Time.unscaledDeltaTime;
                game.Player.Teleport(game.Player.Position, yaw, 0f);
                if (rt != null && camera != null)
                {
                    var previous = camera.targetTexture;
                    var active = RenderTexture.active;
                    watch.Restart();
                    camera.targetTexture = rt;
                    camera.Render();
                    RenderTexture.active = rt;
                    pixel.ReadPixels(new Rect(rw / 2, rh / 2, 1, 1), 0, 0, false);
                    var ms = watch.Elapsed.TotalMilliseconds;
                    camera.targetTexture = previous;
                    RenderTexture.active = active;
                    renders++;
                    renderTotal += ms;
                    if (ms > renderWorst) renderWorst = ms;
                    if (ms > 16.6) renderOver++;
                }
                yield return null;
            }
            if (rt != null)
            {
                rt.Release();
                Destroy(rt);
                Destroy(pixel);
                Debug.Log($"[FrameProbe] render {name} n={renders} avg={(renders > 0 ? renderTotal / renders : 0):0.0}ms worst={renderWorst:0.0}ms over16.6={renderOver}");
            }
            var avg = stageFrames > 0 ? stageTotal / stageFrames : 0f;
            var lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Length;
            var particles = 0;
            foreach (var ps in UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None)) particles += ps.particleCount;
            Debug.Log($"[FrameProbe] stage {name} area={game.CurrentArea?.id} frames={stageFrames} avg={avg:0.0}ms fps={(avg > 0 ? 1000f / avg : 0):0} worst={stageWorst:0.0}ms over16.9={stageOver} views={game.Field.ViewCount} lights={lights} particles={particles}");
            stageName = null;
        }

        System.Collections.IEnumerator Zones(UgGame game)
        {
            yield return new WaitForSecondsRealtime(3f);
            game.Hooks.SetToolTier("pickaxe", 5);
            game.Hooks.TeleportToDepth(game.Ug.firstAreaId, 42f);
            yield return Stage(game, "first", 30f);
            game.Hooks.TeleportToCavern();
            yield return Stage(game, "cavern1", 30f);
            var loadStart = Time.realtimeSinceStartup;
            if (game.SectorCount > 1 && game.Hooks.EnterSector(1))
            {
                Debug.Log($"[FrameProbe] enter sector B {(Time.realtimeSinceStartup - loadStart) * 1000f:0}ms");
                game.Hooks.TeleportToDepth(game.Ug.firstAreaId, game.Zones.Count > 2 ? game.Zones[2].top + 8f : 124f);
                yield return Stage(game, "crystal", 30f);
                if (game.World.geodes.Count > 0)
                {
                    var g = game.World.geodes[0];
                    game.Hooks.Dig(new Vector3Int(g.x - 6, g.y, g.z), new Vector3Int(g.x - 2, g.y + 1, g.z));
                    game.Player.Teleport(game.StandPoint(g.x - 3, g.y, g.z), 90f, 0f);
                    yield return Stage(game, "geode", 20f);
                }
                game.Hooks.TeleportToCavern();
                yield return Stage(game, "deep", 30f);
            }
            if (game.Hooks.TeleportToHeartstone()) yield return Stage(game, "heart", 30f);
            Debug.Log("[FrameProbe] zones done");
            Application.Quit(0);
        }

        public void EndScripts()
        {
            scriptMs = (Time.realtimeSinceStartup - updateStart) * 1000f;
            allocFrame = GC.GetAllocatedBytesForCurrentThread() - allocStart;
        }

        void OnCollapsed(int count)
        {
            collapses++;
            lastCollapseCount = count;
            if (count > collapseMax) collapseMax = count;
            if (count >= 20) bigCount++;
            afterCollapse = 0;
        }

        void TickCollapse(UgGame game)
        {
            if (!collapseHooked)
            {
                collapseHooked = true;
                game.Collapsed += OnCollapsed;
                game.Hooks.SetToolTier("pickaxe", 5);
                if (big)
                {
                    game.Hooks.SetToolTier("drill", 5);
                    game.Hooks.SetToolTier("charge", 5);
                }
                game.Hooks.TeleportToCavern();
                nextCollapseStrike = Time.realtimeSinceStartup + 3f;
                return;
            }
            if (Time.realtimeSinceStartup < nextCollapseStrike) return;
            nextCollapseStrike = Time.realtimeSinceStartup + 0.25f;
            if ((big ? bigCount >= 6 || collapses >= 30 : collapses >= 8) || Time.realtimeSinceStartup > 240f)
            {
                Debug.Log($"[FrameProbe] collapse done count={collapses} worst={collapseWorst:0.0}ms max={collapseMax} big={bigCount} bigWorst={bigWorst:0.0}ms tool={game.Progress.CurrentTool?.id}");
                Application.Quit(0);
                collapseMode = false;
                return;
            }
            var field = game.Field;
            var here = game.Player.Position;
            Chunk best = null;
            var bestScore = 0;
            foreach (var c in field.Chunks)
            {
                if (c.IsBroken || c.IsFalling || !c.HasView) continue;
                if ((c.Position - here).sqrMagnitude > 900f) continue;
                if (c.mineral.hardness > game.Progress.CurrentTool.grade) continue;
                var above = 0;
                for (var dy = 1; dy <= 6; dy++)
                {
                    var up = field.ChunkAt(c.cell + new Vector3Int(0, dy, 0));
                    if (up == null || up.IsBroken) break;
                    above++;
                }
                if (above > bestScore) { bestScore = above; best = c; }
            }
            if (best == null)
            {
                game.Hooks.TeleportToCavern();
                return;
            }
            game.Player.Teleport(best.Position + new Vector3(0f, 0f, -2.2f), 0f, 0f);
            if (big)
            {
                game.Player.LookAt(best.Position);
                game.Hooks.StrikeAimed();
                return;
            }
            for (var i = 0; i < 12 && !best.IsBroken; i++) game.Hooks.Strike(best);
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
