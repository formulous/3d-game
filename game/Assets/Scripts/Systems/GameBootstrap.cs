using System;
using UnityEngine;

namespace Game.Systems
{
    [DefaultExecutionOrder(-1000)]
    public sealed class GameBootstrap : MonoBehaviour
    {
        public static GameBootstrap Instance { get; private set; }
        public static event Action<GameBootstrap> Initialized;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            if (Application.isBatchMode && !Application.isEditor) Application.targetFrameRate = 60;
            else if (!Application.isEditor) GameSettings.ApplyDisplay();
            GameInput.EnableSystem();
            UiFocus.Apply();
            Initialized?.Invoke(this);
        }

        void Update()
        {
            FrameStats.Tick(Time.unscaledDeltaTime);
            PlayClock.Tick(Time.unscaledDeltaTime);
        }

        void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }
    }
}
