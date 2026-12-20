using System.Collections;
using UnityEngine;

namespace Game.Gameplay
{
    public sealed class UgSaveProbe : MonoBehaviour
    {
        public const string Flag = "-ugSaveTest";
        public bool Finished { get; private set; }
        public bool Passed { get; private set; }
        public bool KeepRunning;

        static bool Same(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i]) return false;
            }
            return true;
        }

        IEnumerator Start()
        {
            DontDestroyOnLoad(gameObject);
            bool pass = true;
            var game = UgGame.StartGame();
            yield return new WaitForSeconds(0.5f);
            game.Hooks.SetMoney(777);
            game.Hooks.SetToolTier("pickaxe", 4);
            game.Hooks.SetBagTier(3);
            var room = game.World.startRoom;
            int floor = game.World.zoneFloor;
            var from = new Vector3Int(room.xMin + 1, floor, room.yMin + 1);
            int dug = game.Hooks.Dig(from, new Vector3Int(from.x - 20, floor - 6, from.z - 14));
            dug += game.Hooks.Dig(from, new Vector3Int(from.x + 25, floor - 12, from.z + 3));
            int struck = 0;
            foreach (var chunk in new System.Collections.Generic.List<Chunk>(game.Field.Chunks))
            {
                if (struck >= 12) break;
                if (!chunk.HasView || !chunk.mineral.IsOre || chunk.mineral.hardness > 4 || chunk.cell.z >= game.World.wallBand.yMin) continue;
                int guard = 0;
                while (!chunk.IsBroken && !chunk.IsFalling && guard++ < 40) game.Hooks.Strike(chunk);
                struck++;
            }
            int areaEvents = 0;
            int openEvents = 0;
            game.AreaEntered += _ => areaEvents++;
            game.StrongWallOpened += () => openEvents++;
            game.Hooks.TeleportToCavern();
            yield return new WaitForSeconds(3f);
            game.Hooks.CollectAll();
            yield return null;
            pass &= areaEvents == 1 && openEvents == 1 && game.Bases.Count == 2 && game.CavernEntered;
            Debug.Log("[UgSave] setup dug=" + dug + " struck=" + struck + " areaEvents=" + areaEvents + " openEvents=" + openEvents + " bases=" + game.Bases.Count + " bag=" + game.Bag.Weight.ToString("0.00"));
            var solveWatch = System.Diagnostics.Stopwatch.StartNew();
            int solveLoose = game.Field.SolveCollapse(game.Progress.CurrentTool.grade, true);
            Debug.Log("[UgSave] fullSolve ms=" + solveWatch.Elapsed.TotalMilliseconds.ToString("0.0") + " loose=" + solveLoose);

            string json = JsonUtility.ToJson(game.ExportState());
            var bytes = game.ExportDug();
            bool sameTwice = json == JsonUtility.ToJson(game.ExportState()) && Same(bytes, game.ExportDug());
            var mapBefore = new byte[game.MapWidth * game.MapDepth];
            game.CopyMap(mapBefore);
            int oreLeft = game.Field.MineralChunksLeft;
            int views = game.Field.ViewCount;
            float weight = game.Bag.Weight;
            pass &= sameTwice;
            Debug.Log("[UgSave] export jsonBytes=" + json.Length + " dugBytes=" + bytes.Length + " sameTwice=" + sameTwice + " oreLeft=" + oreLeft + " views=" + views + " chunks=" + game.Field.SolidCount);

            game.Shutdown();
            yield return null;
            yield return null;
            float t0 = Time.realtimeSinceStartup;
            var restored = UgGame.StartGame(new UgOptions { save = JsonUtility.FromJson<UgSave>(json), dug = bytes });
            float ms = (Time.realtimeSinceStartup - t0) * 1000f;
            int areaAgain = 0;
            restored.AreaEntered += _ => areaAgain++;
            yield return new WaitForSeconds(1f);
            var mapAfter = new byte[restored.MapWidth * restored.MapDepth];
            restored.CopyMap(mapAfter);
            string json2 = JsonUtility.ToJson(restored.ExportState());
            bool same = Same(bytes, restored.ExportDug()) && Same(mapBefore, mapAfter);
            var a = JsonUtility.FromJson<UgSave>(json);
            var b = JsonUtility.FromJson<UgSave>(json2);
            bool state = a.money == b.money && a.bagTier == b.bagTier && a.wallOpenedAt == b.wallOpenedAt && a.areaEnteredAt == b.areaEnteredAt && (a.playerPosition - b.playerPosition).magnitude < 0.5f && a.cavernBase == b.cavernBase;
            bool ok = same && state && restored.DugRestored && restored.Progress.Money == 777 && restored.Progress.CurrentTool.tier == 4 && restored.Field.MineralChunksLeft == oreLeft && Mathf.Approximately(restored.Bag.Weight, weight) && restored.Bases.Count == 2 && restored.Bases[1].active && areaAgain == 0 && restored.CurrentArea.id == restored.Balance.underground.cavern.id;
            pass &= ok;
            Debug.Log("[UgSave] restore ms=" + ms.ToString("0") + " dugAndMapEqual=" + same + " stateEqual=" + state + " dugRestored=" + restored.DugRestored + " area=" + restored.CurrentArea.id + " areaEventsAgain=" + areaAgain + " bases=" + restored.Bases.Count + " oreLeft=" + restored.Field.MineralChunksLeft + " views=" + restored.Field.ViewCount + " ok=" + ok);

            restored.Shutdown();
            yield return null;
            yield return null;
            var inRock = JsonUtility.FromJson<UgSave>(json);
            inRock.playerPosition = new Vector3((room.xMin - 6) + 0.5f, game.World.zoneFloor + 0.1f, (room.yMin - 20) + 0.5f);
            var stuck = UgGame.StartGame(new UgOptions { save = inRock, dug = bytes });
            yield return new WaitForSeconds(0.5f);
            bool moved = (stuck.Player.Position - stuck.World.startSpawn).magnitude < 1f && stuck.DugRestored;
            pass &= moved;
            Debug.Log("[UgSave] savedInsideRock movedToStart=" + moved + " pos=" + stuck.Player.Position.ToString("0.0"));

            stuck.Shutdown();
            yield return null;
            yield return null;
            var broken = (byte[])bytes.Clone();
            broken[4] ^= 0x5a;
            var dropped = UgGame.StartGame(new UgOptions { save = JsonUtility.FromJson<UgSave>(json), dug = broken });
            yield return new WaitForSeconds(0.5f);
            bool droppedOk = !dropped.DugRestored && dropped.Progress.Money == 777 && dropped.Bases.Count == 1 && !dropped.CavernEntered && (dropped.Player.Position - dropped.World.startSpawn).magnitude < 1f && dropped.Field.MineralChunksLeft == dropped.Field.MineralChunksTotal;
            pass &= droppedOk;
            Debug.Log("[UgSave] dataMismatch dugDropped=" + droppedOk + " money=" + dropped.Progress.Money);

            dropped.Shutdown();
            yield return null;
            yield return null;
            var fresh = UgGame.StartGame();
            bool clean = fresh.Progress.Money == 0 && fresh.Progress.CurrentTool.tier == 1 && fresh.Bag.Weight == 0f && fresh.Bases.Count == 1 && fresh.StrongWallFoundAt < 0f && fresh.Field.MineralChunksLeft == fresh.Field.MineralChunksTotal;
            pass &= clean;
            Debug.Log("[UgSave] fresh clean=" + clean);
            Debug.Log("[UgSave] RESULT " + (pass ? "PASS" : "FAIL"));
            Passed = pass;
            Finished = true;
            if (KeepRunning)
            {
                fresh.Shutdown();
                yield break;
            }
            yield return new WaitForSeconds(0.5f);
            Application.Quit(pass ? 0 : 1);
        }
    }
}
