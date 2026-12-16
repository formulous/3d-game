using System;
using UnityEngine;

namespace Game.Gameplay
{
    [Serializable]
    public sealed class MineralDef
    {
        public string id;
        public string name;
        public int tier;
        public int hardness = 1;
        public float durability = 1f;
        public int value;
        public float weight;
        public int pieces;
        public float share;
        public int veinSize = 3;
        public float[] color;

        public Color Color => color != null && color.Length >= 3 ? new Color(color[0], color[1], color[2]) : Color.gray;
        public bool DropsOre => pieces > 0;
    }

    [Serializable]
    public sealed class ToolDef
    {
        public string id;
        public string family;
        public string name;
        public string mode = "strike";
        public int tier = 1;
        public int grade = 1;
        public float power = 1f;
        public float hitsPerSecond = 1f;
        public float radius;
        public int maxTargets = 1;
        public float reach = 3f;
        public int price;
        public string requiresFamily;
        public int requiresTier;

        public bool IsHold => mode == "hold";
    }

    [Serializable]
    public sealed class BagDef
    {
        public int tier = 1;
        public float capacity;
        public int price;
    }

    [Serializable]
    public sealed class RoomDef
    {
        public int width = 14;
        public int height = 5;
        public int depth = 12;
        public float chunkSize = 1f;
        public int wallDepth = 2;
        public int pillars;
        public int pillarMinHeight = 2;
        public int pillarMaxHeight = 4;
        public int overhangLimit = 1;
        public int seed = 1;
        public string baseMineral = "rock";
        public float counterRadius = 2.5f;
        public Vector3 counter;
        public Vector3 spawn;
        public float spawnYaw;
    }

    [Serializable]
    public sealed class PlayerDef
    {
        public float moveSpeed = 5f;
        public float jumpHeight = 1.2f;
        public float gravity = 24f;
        public float height = 1.8f;
        public float radius = 0.35f;
        public float eyeHeight = 1.6f;
        public float lookDegreesPerPixel = 0.09f;
        public float maxPitch = 85f;
    }

    [Serializable]
    public sealed class PickupDef
    {
        public float magnetRadius = 2.5f;
        public float collectRadius = 0.4f;
        public float pickupDelay = 0.4f;
        public float magnetSpeed = 3f;
        public float magnetAccel = 40f;
        public float pieceSize = 0.25f;
        public int maxPieces = 600;
        public float burstSpeed = 2.5f;
    }

    [Serializable]
    public sealed class FeelDef
    {
        public float hitstopScale = 0.02f;
        public float hitstopHit;
        public float hitstopBreak;
        public float hitstopBounce;
        public float hitstopDrillBreak;
        public float shakeHit;
        public float shakeBreak;
        public float shakeBounce;
        public float shakeDrill;
        public float shakeCollapsePerChunk;
        public float shakeCollapseMax = 1f;
        public float shakeDecay = 2.5f;
        public float shakeAngle = 2f;
        public float shakeOffset = 0.05f;
        public float shakeFrequency = 28f;
        public float kickHit;
        public float kickBounce;
        public float kickRecover = 12f;
        public float squashAmount;
        public float squashTime = 0.18f;
        public float damageDarken;
        public int chipsHit;
        public int chipsBreak;
        public int dustBreak;
        public int sparksBounce;
        public float chipSpeed = 4f;
        public float swingImpact = 0.3f;
        public float bounceRecover;
        public float collapseShudder;
        public float collapseDelayPerLevel;
        public float fallGravity = 22f;
    }

    [Serializable]
    public sealed class BalanceData
    {
        public const string ResourcePath = "M0Balance";

        public MineralDef[] minerals;
        public ToolDef[] tools;
        public BagDef[] bags;
        public RoomDef room = new RoomDef();
        public PlayerDef player = new PlayerDef();
        public PickupDef pickup = new PickupDef();
        public FeelDef feel = new FeelDef();

        public static BalanceData Load(string json = null)
        {
            if (string.IsNullOrEmpty(json))
            {
                var asset = Resources.Load<TextAsset>(ResourcePath);
                if (asset == null) throw new InvalidOperationException("Resources/" + ResourcePath + " 없음");
                json = asset.text;
            }
            var data = JsonUtility.FromJson<BalanceData>(json);
            if (data.minerals == null) data.minerals = new MineralDef[0];
            if (data.tools == null) data.tools = new ToolDef[0];
            if (data.bags == null) data.bags = new BagDef[0];
            return data;
        }

        public MineralDef FindMineral(string id)
        {
            for (int i = 0; i < minerals.Length; i++)
            {
                if (minerals[i].id == id) return minerals[i];
            }
            return null;
        }

        public int MineralIndex(string id)
        {
            for (int i = 0; i < minerals.Length; i++)
            {
                if (minerals[i].id == id) return i;
            }
            return -1;
        }
    }
}
