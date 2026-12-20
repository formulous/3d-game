using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Gameplay.PlayTests
{
    public class UgBotPlayTests
    {
        static float Env(string name, float fallback)
        {
            string value = Environment.GetEnvironmentVariable(name);
            return float.TryParse(value, out float parsed) ? parsed : fallback;
        }

        [UnityTest]
        [Timeout(3600000)]
        public IEnumerator BotPlaysTheGame()
        {
            if (Environment.GetEnvironmentVariable("UGBOT") != "1")
            {
                Assert.Ignore("UGBOT=1일 때만 실행");
                yield break;
            }
            if (UgGame.Instance != null)
            {
                UgGame.Instance.Shutdown();
                yield return null;
                yield return null;
            }
            float old = Time.captureDeltaTime;
            Time.captureDeltaTime = 1f / Env("UGBOT_FPS", 30f);
            var bot = UgAutoPlayer.StartForTest((int)Env("UGBOT_SEED", 0f), Env("UGBOT_SPEED", 1f), Env("UGBOT_LIMIT", 1800f), (int)Env("UGBOT_TIER", 0f), Environment.GetEnvironmentVariable("UGBOT_SHOTS"));
            bot.startSector = (int)Env("UGBOT_SECTOR", 0f);
            float guard = Time.realtimeSinceStartup + Env("UGBOT_REAL", 1500f);
            while (!bot.Finished && Time.realtimeSinceStartup < guard) yield return null;
            Time.captureDeltaTime = old;
            Time.timeScale = 1f;
            bool finished = bot.Finished;
            if (UgGame.Instance != null) UgGame.Instance.Shutdown();
            yield return null;
            Assert.IsTrue(finished, "봇이 제한 시간 안에 끝나지 않음");
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator SaveRoundTripProbePasses()
        {
            if (UgGame.Instance != null)
            {
                UgGame.Instance.Shutdown();
                yield return null;
                yield return null;
            }
            var go = new GameObject("UgSaveProbe");
            var probe = go.AddComponent<UgSaveProbe>();
            probe.KeepRunning = true;
            float guard = Time.realtimeSinceStartup + 300f;
            while (!probe.Finished && Time.realtimeSinceStartup < guard) yield return null;
            bool finished = probe.Finished;
            bool passed = probe.Passed;
            UnityEngine.Object.Destroy(go);
            if (UgGame.Instance != null) UgGame.Instance.Shutdown();
            yield return null;
            Assert.IsTrue(finished, "저장 점검이 끝나지 않음");
            Assert.IsTrue(passed, "저장 점검 실패([UgSave] 로그 참고)");
        }
    }
}
