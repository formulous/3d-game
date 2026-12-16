using System.Collections;
using UnityEngine;

namespace Game.Gameplay
{
    public sealed class M1SaveProbe : MonoBehaviour
    {
        public const string Flag = "-m1SaveTest";

        IEnumerator Start()
        {
            DontDestroyOnLoad(gameObject);
            var game = M1Game.StartGame();
            yield return new WaitForSeconds(1f);
            game.Hooks.SetMoney(777);
            game.Hooks.SetToolTier("pickaxe", 3);
            game.Hooks.SetBagTier(3);
            game.Hooks.TeleportToEntrance("copper");
            yield return null;
            game.EnterMine("copper");
            yield return new WaitForSeconds(0.5f);
            var room = game.Hooks.Room("copper");
            int broken = 0;
            foreach (var chunk in room.Chunks)
            {
                if (broken >= 25) break;
                if (!chunk.HasView || chunk.cell.z > 12) continue;
                int guard = 0;
                while (!chunk.IsBroken && !chunk.IsFalling && guard++ < 20) game.Hooks.Strike(chunk);
                broken++;
            }
            yield return new WaitForSeconds(3f);
            game.Hooks.CollectAll();
            int oreLeft = room.MineralChunksLeft;
            float weight = game.Bag.Weight;
            var first = game.ExportState();
            string a = JsonUtility.ToJson(first);
            string again = JsonUtility.ToJson(game.ExportState());
            Debug.Log("[M1Save] export bytes=" + a.Length + " sameTwice=" + (a == again) + " oreLeft=" + oreLeft + " bag=" + weight);

            game.Shutdown();
            yield return null;
            yield return null;
            float t0 = Time.realtimeSinceStartup;
            var restored = M1Game.StartGame(new M1Options { save = JsonUtility.FromJson<M1Save>(a) });
            float ms = (Time.realtimeSinceStartup - t0) * 1000f;
            string b = JsonUtility.ToJson(restored.ExportState());
            var restoredRoom = restored.Hooks.Room("copper");
            bool ok = a == b
                && restored.Progress.Money == 777
                && restored.Progress.CurrentTool.tier == 3
                && restored.Progress.BagTier == 3
                && restored.Location.mineId == "copper"
                && restoredRoom.MineralChunksLeft == oreLeft
                && Mathf.Approximately(restored.Bag.Weight, weight);
            Debug.Log("[M1Save] restore ms=" + ms.ToString("0") + " jsonEqual=" + (a == b) + " location=" + restored.Location.name + " oreLeft=" + restoredRoom.MineralChunksLeft + " bag=" + restored.Bag.Weight + " money=" + restored.Progress.Money);
            yield return new WaitForSeconds(1f);

            restored.Shutdown();
            yield return null;
            yield return null;
            var fresh = M1Game.StartGame();
            bool clean = fresh.Progress.Money == 0 && fresh.Location.kind == LocationKind.Outside && fresh.Progress.CurrentTool.tier == 1 && fresh.Bag.Weight == 0f && !fresh.FindMine("copper").IsBuilt;
            Debug.Log("[M1Save] fresh clean=" + clean + " location=" + fresh.Location.name);
            Debug.Log("[M1Save] RESULT " + (ok && clean ? "PASS" : "FAIL"));
            yield return new WaitForSeconds(0.5f);
            Application.Quit(ok && clean ? 0 : 1);
        }
    }
}
