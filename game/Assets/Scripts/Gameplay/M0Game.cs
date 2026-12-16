using System;
using System.Collections.Generic;
using Game.Systems;
using UnityEngine;

namespace Game.Gameplay
{
    public sealed class M0Options
    {
        public int seed;
        public string balanceJson;
    }

    public sealed class M0Hooks
    {
        readonly M0Game game;

        internal M0Hooks(M0Game game)
        {
            this.game = game;
        }

        public void SetMoney(int amount)
        {
            game.Progress.SetMoney(amount);
        }

        public void SetToolTier(string family, int tier)
        {
            game.Progress.SetToolTier(family, tier);
        }

        public void SetBagTier(int tier)
        {
            game.Progress.SetBagTier(tier);
        }

        public HitResult Strike(Chunk chunk)
        {
            var tool = game.Progress.CurrentTool;
            if (chunk == null || chunk.IsBroken || chunk.IsFalling || tool == null) return HitResult.Bounce;
            var normal = (game.Player.EyePosition - chunk.Position).normalized;
            var result = game.Mining.Apply(chunk, tool, chunk.Position + normal * (game.Room.ChunkSize * 0.5f), normal);
            if (result == HitResult.Break) game.Room.SolveCollapse(tool.grade);
            return result;
        }

        public bool StrikeAimed()
        {
            return game.Mining.ImpactNow();
        }

        public int CollectAll()
        {
            return game.Pieces.CollectAll(game.Bag);
        }
    }

    public sealed class M0Game : MonoBehaviour
    {
        public static M0Game Instance { get; private set; }
        public static event Action<M0Game> Started;

        Transform world;
        readonly List<CaveRoom> rooms = new List<CaveRoom>();
        Feel feel;
        Effects effects;
        bool atCounter;
        float rejectCooldown;

        public event Action CounterEntered;
        public event Action CounterExited;
        public event Action CounterOpenRequested;
        public event Action PickupRejected;
        public event Action OffersChanged;
        public event Action<HitReport> ChunkHit;
        public event Action<int> Collapsed;

        public BalanceData Balance { get; private set; }
        public Bag Bag { get; private set; }
        public Progression Progress { get; private set; }
        public CaveRoom Room { get; private set; }
        public OrePieces Pieces { get; private set; }
        public PlayerController Player { get; private set; }
        public MiningTool Mining { get; private set; }
        public M0Hooks Hooks { get; private set; }
        public Feel Feel => feel;

        public AimState Aim => Mining.Aim.state;
        public AimInfo AimInfo => Mining.Aim;
        public bool AtCounter => atCounter;
        public Vector3 CounterPosition => Balance.room.counter;
        public Vector3 SpawnPosition => Balance.room.spawn;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            Started = null;
        }

        public static M0Game StartGame(M0Options options = null)
        {
            if (Instance != null) return Instance;
            var go = new GameObject("M0Game");
            var game = go.AddComponent<M0Game>();
            game.Build(options ?? new M0Options());
            Instance = game;
            Started?.Invoke(game);
            return game;
        }

        void Build(M0Options options)
        {
            Balance = BalanceData.Load(options.balanceJson);
            int seed = options.seed != 0 ? options.seed : Balance.room.seed;
            world = new GameObject("M0World").transform;
            feel = new Feel(Balance.feel);
            effects = new Effects(world, Balance.feel);
            Bag = new Bag();
            Progress = new Progression(Balance, Bag);
            Pieces = new OrePieces(Balance.pickup, world);
            var def = Balance.room;
            var origin = new Vector3(-def.width * def.chunkSize * 0.5f, 0f, 0f);
            var roomRoot = new GameObject("CaveRoom").transform;
            roomRoot.SetParent(world, false);
            RoomShell.Build(roomRoot, origin, def.width * def.chunkSize, def.height * def.chunkSize, def.depth * def.chunkSize);
            var c = def.counter;
            Graybox.Box("Counter", roomRoot, new Vector3(c.x, 0.5f, c.z), new Vector3(2f, 1f, 0.7f), RoomShell.MarkerColor, true, true);
            Graybox.Box("CounterSign", roomRoot, new Vector3(c.x, 2.3f, c.z - 0.6f), new Vector3(1.4f, 0.7f, 0.1f), RoomShell.MarkerColor, false, false);
            Graybox.Box("CounterPostL", roomRoot, new Vector3(c.x - 0.9f, 1.3f, c.z - 0.6f), new Vector3(0.1f, 2.6f, 0.1f), RoomShell.MarkerColor, false, false);
            Graybox.Box("CounterPostR", roomRoot, new Vector3(c.x + 0.9f, 1.3f, c.z - 0.6f), new Vector3(0.1f, 2.6f, 0.1f), RoomShell.MarkerColor, false, false);
            Room = new CaveRoom("m0", Balance, generation => RoomLayout.Generate(def, Balance.minerals, seed + generation), seed, origin, def.chunkSize, def.overhangLimit, false, roomRoot, effects, Pieces, feel);
            rooms.Add(Room);
            Player = new PlayerController(Balance.player, world, Balance.room.spawn, Balance.room.spawnYaw);
            Pieces.BindPlayer(Player.Collider);
            feel.Bind(Player.ShakePivot);
            Mining = new MiningTool(Balance, Progress, Player, () => rooms, effects, feel);
            Hooks = new M0Hooks(this);
            EnsureLight();

            Progress.OffersChanged += () => OffersChanged?.Invoke();
            Progress.ToolChanged += () => Room.SolveCollapse(Progress.CurrentTool.grade);
            Room.Hit += report => ChunkHit?.Invoke(report);
            Room.Collapsed += count => Collapsed?.Invoke(count);
        }

        void EnsureLight()
        {
            foreach (var existing in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (existing.type == LightType.Directional) return;
            }
            var go = new GameObject("M0Light");
            go.transform.SetParent(world, false);
            go.transform.rotation = Quaternion.Euler(58f, 28f, 0f);
            var sun = go.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.1f;
            sun.shadows = LightShadows.Soft;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            Player.Tick(dt);
            Mining.Tick(dt);
            Room.Tick(dt);
            if (Pieces.Tick(dt, Player.ChestPosition, Bag))
            {
                if (rejectCooldown <= 0f)
                {
                    rejectCooldown = 0.5f;
                    PickupRejected?.Invoke();
                }
            }
            rejectCooldown -= dt;
            TickCounter();
            feel.Tick(Time.unscaledDeltaTime);
        }

        void TickCounter()
        {
            var delta = Player.Position - CounterPosition;
            delta.y = 0f;
            bool near = delta.sqrMagnitude <= Balance.room.counterRadius * Balance.room.counterRadius;
            if (near != atCounter)
            {
                atCounter = near;
                if (near) CounterEntered?.Invoke();
                else CounterExited?.Invoke();
            }
            if (atCounter && GameInput.WasPressed(GameInput.Interact)) CounterOpenRequested?.Invoke();
        }

        public int SellAll()
        {
            return Progress.Sell(Bag);
        }

        public IReadOnlyList<UpgradeOffer> GetOffers()
        {
            return Progress.GetOffers();
        }

        public PurchaseResult TryPurchase(string id)
        {
            return Progress.TryPurchase(id);
        }

        public bool RegenerateRoom()
        {
            Room.Regenerate();
            if (Room.ChunkAtPoint(Player.Position + Vector3.up * 0.5f) != null || Room.ChunkAtPoint(Player.EyePosition) != null)
            {
                Player.Teleport(SpawnPosition, Player.Yaw, Player.Pitch);
            }
            Pieces.MoveOutOf(Room, SpawnPosition);
            return true;
        }

        public void Shutdown()
        {
            if (feel != null) feel.Cancel();
            if (Mining != null) Mining.Dispose();
            if (Player != null) Player.Dispose();
            if (world != null) Destroy(world.gameObject);
            if (Instance == this) Instance = null;
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
