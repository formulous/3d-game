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
        public string drop;
        public string shape = "";
        public bool goal;
        public string look = "";
        public float[] fleck;
        public float fleckAmount;

        [NonSerialized] public MineralDef dropDef;

        public int Value => value;
        public bool IsOre => tier > 0 && pieces > 0;
        public MineralDef Drop => dropDef ?? this;

        public Color Color => color != null && color.Length >= 3 ? new Color(color[0], color[1], color[2]) : Color.gray;
        public bool DropsOre => pieces > 0;
        public bool HasFleck => fleckAmount > 0f && fleck != null && fleck.Length >= 3;
        public Color FleckColor => new Color(fleck[0], fleck[1], fleck[2]);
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
        public float fuse;
        public int price;
        public string requiresFamily;
        public int requiresTier;
        public string[] unlocks;
        public string area = "";
        public string section = "";

        public bool IsHold => mode == "hold";
    }

    [Serializable]
    public sealed class GearDef
    {
        public string id;
        public string name;
        public int tier = 1;
        public int price;
        public float value;
        public string detail = "";
        public string area = "";
    }

    [Serializable]
    public sealed class BagDef
    {
        public int tier = 1;
        public float capacity;
        public int price;
        public string area = "";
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
        public float stepHeight = 0.3f;
        public float landSlow = 0.45f;
        public float landSlowFrom = 3f;
        public float landSlowPerMeter = 0.04f;
        public float landSlowMax = 0.7f;
        public float landShakePerMeter = 0.05f;
        public float struckPush = 4f;
        public float returnHoldSeconds = 1.2f;
        public float moveSpeed = 5f;
        public float jumpHeight = 1.2f;
        public float gravity = 24f;
        public float height = 1.8f;
        public float radius = 0.35f;
        public float eyeHeight = 1.6f;
        public float sprintSpeed;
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
        public int bigCollapse = 10;
        public int collapseBatch = 150;
        public float bigCollapseSlow = 0.15f;
        public float bigCollapseSlowScale = 0.3f;
        public float bigCollapseShake = 0.45f;
        public float surgeSeconds = 2.5f;
        public float surgeMagnet = 3f;
        public float comboWindow = 2f;
        public float heavyFall = 6f;
        public float heavyFallShake = 0.5f;
        public float heavyFallRange = 30f;
        public int heartStages = 5;
        public float heartSlow = 1.2f;
        public float heartSlowScale = 0.15f;
        public float heartShake = 0.6f;
        public string heartGem = "";
        public int heartGems = 4;
        public string heartRoomName = "심장석의 방";
    }

    [Serializable]
    public sealed class PocketDef
    {
        public string id;
        public string name;
        public string where = "zone";
        public int count;
        public float radius = 1f;
        public string mineral;
        public float fill = 0.7f;
        public bool hollow;
        public int near = 2;
        public float[] glow;
        public string[] props;
        public float propScale = 0.6f;
    }

    [Serializable]
    public sealed class CompDef
    {
        public string mineral;
        public float share;
        public int veinSize = 4;
    }

    [Serializable]
    public sealed class UgClusterDef
    {
        public string mineral;
        public float scale = 10f;
        public float cover = 0.2f;
        public float depthBias;
        public float depthFrom;
    }

    [Serializable]
    public sealed class UgVeinDef
    {
        public string id;
        public CompDef[] ores;
        public int count = 4;
        public int sizeMin = 8;
        public int sizeMax = 16;
        public string host = "";
        public int nearStart;
        public int depthMin;
        public int depthMax;
    }

    [Serializable]
    public sealed class UgWallDef
    {
        public string mineral = "gate";
        public int thickness = 6;
        public float leakRange = 10f;
        public float leakLight = 0.9f;
        public float leakCurve = 1f;
    }

    [Serializable]
    public sealed class UgCavernDef
    {
        public string heartMineral = "";
        public float[] tint;
        public string id = "cavern1";
        public string name = "울림 공동";
        public string subtitle = "";
        public int width = 84;
        public int depth = 110;
        public int ceilMin = 25;
        public int ceilMax = 30;
        public int drop = 12;
        public int digDepth;
        public int pitRadius = 5;
        public float pitAt = 0.8f;
        public string plateMineral = "";
        public int plateThickness = 4;
        public float slopeStart = 8f;
        public float slopeEnd = 0.7f;
        public int shafts = 6;
        public float shaftRadiusMin = 5f;
        public float shaftRadiusMax = 8f;
        public float shaftLight = 1f;
        public float relief = 3f;
        public float reliefScale = 26f;
        public int rind = 3;
        public int rindMin = 5;
        public int rindMax = 9;
        public int pillars = 9;
        public float pillarRadiusMin = 2f;
        public float pillarRadiusMax = 3.5f;
        public int pillarHeightMin = 6;
        public int pillarHeightMax = 10;
        public string baseMineral = "rock";
        public UgClusterDef[] clusters;
        public UgVeinDef[] veins;
        public float light = 1f;
        public float haze = 0.006f;
        public float hazeTone = 0.3f;
        public float baseOffset = 3f;
    }

    [Serializable]
    public sealed class UgZonePreview
    {
        public string id;
        public string name;
        public int top;
        public int limit;
    }

    [Serializable]
    public sealed class UgDef
    {
        public int seed = 1;
        public float chunkSize = 1f;
        public int overhangLimit = 1;
        public string firstAreaId = "first";
        public string firstAreaName = "첫 굴";
        public string firstAreaSubtitle = "";
        public int firstAreaDepth;
        public string startBaseId = "start";
        public int geodes;
        public string geodeName = "정동";
        public PocketDef[] pockets;
        public float geodeRadius = 3.4f;
        public int geodeHeight = 5;
        public string startBaseName = "시작 방";
        public float[] lampTint;
        public int seedOffset;
        public string cavernBaseName = "공동 거점";
        public int width = 72;
        public int depth = 72;
        public int digHeight = 4;
        public int digDepth;
        public string guideVein = "";
        public int guideDistance = 5;
        public int guideSize = 8;
        public int startSize = 3;
        public int wallDistance = 18;
        public string baseMineral = "rock";
        public int softRadius = 4;
        public UgClusterDef[] clusters;
        public int weakPaths = 5;
        public int weakPathWidth = 2;
        public int weakPathMinLength = 14;
        public UgVeinDef[] veins;
        public int nearStartRadius = 6;
        public float traceRadius = 2.5f;
        public float traceStrong = 0.1f;
        public float traceWeak = 0.04f;
        public UgWallDef wall = new UgWallDef();
        public UgCavernDef cavern = new UgCavernDef();
        public float lampRange = 9f;
        public float lampDark = 0.04f;
        public float baseRadius = 3.5f;
        public float baseArriveRadius = 6f;
        public int goalDepth = 300;
        public UgZonePreview[] zonesAhead;
    }

    [Serializable]
    public sealed class BalanceData
    {
        public const string ResourcePath = "M0Balance";
        public const string UgResourcePath = "UgBalance";

        public MineralDef[] minerals;
        public GearDef[] gears;
        public UgDef deeper;
        public ToolDef[] tools;
        public BagDef[] bags;
        public RoomDef room = new RoomDef();
        public PlayerDef player = new PlayerDef();
        public PickupDef pickup = new PickupDef();
        public FeelDef feel = new FeelDef();
        public UgDef underground = new UgDef();

        public static BalanceData LoadUg(string json = null)
        {
            return Load(json, UgResourcePath);
        }

        public static BalanceData Load(string json = null)
        {
            return Load(json, ResourcePath);
        }

        static BalanceData Load(string json, string path)
        {
            if (string.IsNullOrEmpty(json))
            {
                var asset = Resources.Load<TextAsset>(path);
                if (asset == null) throw new InvalidOperationException("Resources/" + path + " 없음");
                json = asset.text;
            }
            var data = JsonUtility.FromJson<BalanceData>(json);
            if (data.minerals == null) data.minerals = new MineralDef[0];
            if (data.tools == null) data.tools = new ToolDef[0];
            if (data.bags == null) data.bags = new BagDef[0];
            foreach (var mineral in data.minerals)
            {
                mineral.dropDef = string.IsNullOrEmpty(mineral.drop) ? null : data.FindMineral(mineral.drop);
            }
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
