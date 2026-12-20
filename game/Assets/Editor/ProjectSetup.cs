using System.IO;
using System.Linq;
using System.Reflection;
using Game.Systems;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    public static class ProjectSetup
    {
        public const string SettingsFolder = "Assets/Settings";
        public const string ScenesFolder = "Assets/Scenes";
        public const string PipelinePath = SettingsFolder + "/URP.asset";
        public const string RendererPath = SettingsFolder + "/URP_Renderer.asset";
        public const string InputActionsPath = SettingsFolder + "/GameInput.inputactions";
        public const string BootScenePath = ScenesFolder + "/Boot.unity";

        [MenuItem("Game/Project Setup")]
        public static void Run()
        {
            EnsureFolder(SettingsFolder);
            EnsureFolder(ScenesFolder);
            SetupRenderPipeline();
            SetupPlayerSettings();
            SetupInputActions();
            SetupBootScene();
            AssetDatabase.SaveAssets();
            Debug.Log("[ProjectSetup] done");
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        static void SetupRenderPipeline()
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipeline == null)
            {
                var renderer = CreateRendererData();
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, PipelinePath);
            }
            GraphicsSettings.defaultRenderPipeline = pipeline;
            var current = QualitySettings.GetQualityLevel();
            for (var i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = null;
            }
            QualitySettings.SetQualityLevel(current, false);
            PlayerSettings.colorSpace = ColorSpace.Linear;
            MoveIntoSettings("Assets/UniversalRenderPipelineGlobalSettings.asset");
            MoveIntoSettings("Assets/DefaultVolumeProfile.asset");
        }

        static void MoveIntoSettings(string path)
        {
            if (AssetDatabase.LoadMainAssetAtPath(path) == null) return;
            var target = SettingsFolder + "/" + Path.GetFileName(path);
            if (AssetDatabase.LoadMainAssetAtPath(target) != null) return;
            var error = AssetDatabase.MoveAsset(path, target);
            if (!string.IsNullOrEmpty(error)) Debug.LogError($"[ProjectSetup] move failed {path}: {error}");
        }

        static ScriptableRendererData CreateRendererData()
        {
            var method = typeof(UniversalRenderPipelineAsset).GetMethod("CreateRendererAsset", BindingFlags.Static | BindingFlags.NonPublic);
            if (method != null)
            {
                return (ScriptableRendererData)method.Invoke(null, new object[] { RendererPath, RendererType.UniversalRenderer, false, "Renderer" });
            }
            var data = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(data, RendererPath);
            return data;
        }

        static void SetupPlayerSettings()
        {
            PlayerSettings.companyName = "g-game";
            PlayerSettings.productName = "g-game";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone, "com.ggame.game");
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultIsNativeResolution = false;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;

            var playerSettings = Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings");
            var so = new SerializedObject(playerSettings);
            var handler = so.FindProperty("activeInputHandler");
            if (handler != null && handler.intValue != 1)
            {
                handler.intValue = 1;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        static void SetupInputActions()
        {
            var json = BuildInputActions().ToJson();
            if (!File.Exists(InputActionsPath) || File.ReadAllText(InputActionsPath) != json)
            {
                File.WriteAllText(InputActionsPath, json);
                AssetDatabase.ImportAsset(InputActionsPath, ImportAssetOptions.ForceSynchronousImport);
            }
            InputSystem.actions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
        }

        static InputActionAsset BuildInputActions()
        {
            var asset = ScriptableObject.CreateInstance<InputActionAsset>();
            asset.name = "GameInput";
            asset.AddControlScheme("KeyboardMouse").WithRequiredDevice("<Keyboard>").WithRequiredDevice("<Mouse>");
            asset.AddControlScheme("Gamepad").WithRequiredDevice("<Gamepad>");

            var map = asset.AddActionMap(GameInput.PlayerMapName);

            var move = map.AddAction(GameInput.MoveName, InputActionType.Value, expectedControlLayout: "Vector2");
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w", "KeyboardMouse")
                .With("Down", "<Keyboard>/s", "KeyboardMouse")
                .With("Left", "<Keyboard>/a", "KeyboardMouse")
                .With("Right", "<Keyboard>/d", "KeyboardMouse");
            move.AddBinding("<Gamepad>/leftStick", groups: "Gamepad");

            var look = map.AddAction(GameInput.LookName, InputActionType.Value, expectedControlLayout: "Vector2");
            look.AddBinding("<Mouse>/delta", groups: "KeyboardMouse");
            look.AddBinding("<Gamepad>/rightStick", groups: "Gamepad");

            var mine = map.AddAction(GameInput.MineName, InputActionType.Button);
            mine.AddBinding("<Mouse>/leftButton", groups: "KeyboardMouse");
            mine.AddBinding("<Gamepad>/rightTrigger", groups: "Gamepad");

            var interact = map.AddAction(GameInput.InteractName, InputActionType.Button);
            interact.AddBinding("<Keyboard>/e", groups: "KeyboardMouse");
            interact.AddBinding("<Gamepad>/buttonWest", groups: "Gamepad");

            var sprint = map.AddAction(GameInput.SprintName, InputActionType.Button);
            sprint.AddBinding("<Keyboard>/leftShift", groups: "KeyboardMouse");
            sprint.AddBinding("<Gamepad>/leftStickPress", groups: "Gamepad");

            var jump = map.AddAction(GameInput.JumpName, InputActionType.Button);
            jump.AddBinding("<Keyboard>/space", groups: "KeyboardMouse");
            jump.AddBinding("<Gamepad>/buttonSouth", groups: "Gamepad");

            var inventory = map.AddAction(GameInput.InventoryName, InputActionType.Button);
            inventory.AddBinding("<Keyboard>/tab", groups: "KeyboardMouse");
            inventory.AddBinding("<Gamepad>/buttonNorth", groups: "Gamepad");

            var returnBase = map.AddAction(GameInput.ReturnBaseName, InputActionType.Button);
            returnBase.AddBinding("<Keyboard>/r", groups: "KeyboardMouse");
            returnBase.AddBinding("<Gamepad>/dpad/down", groups: "Gamepad");

            var portableShop = map.AddAction(GameInput.PortableShopName, InputActionType.Button);
            portableShop.AddBinding("<Keyboard>/b", groups: "KeyboardMouse");
            portableShop.AddBinding("<Gamepad>/dpad/up", groups: "Gamepad");

            var system = asset.AddActionMap(GameInput.SystemMapName);

            var pause = system.AddAction(GameInput.PauseName, InputActionType.Button);
            pause.AddBinding("<Keyboard>/escape", groups: "KeyboardMouse");
            pause.AddBinding("<Gamepad>/start", groups: "Gamepad");

            var close = system.AddAction(GameInput.MenuCloseName, InputActionType.Button);
            close.AddBinding("<Keyboard>/e", groups: "KeyboardMouse");
            close.AddBinding("<Gamepad>/buttonEast", groups: "Gamepad");

            var mapToggle = system.AddAction(GameInput.MapToggleName, InputActionType.Button);
            mapToggle.AddBinding("<Keyboard>/tab", groups: "KeyboardMouse");
            mapToggle.AddBinding("<Gamepad>/select", groups: "Gamepad");

            var fps = system.AddAction(GameInput.ToggleFpsName, InputActionType.Button);
            fps.AddBinding("<Keyboard>/f3", groups: "KeyboardMouse");

            return asset;
        }

        static void SetupBootScene()
        {
            if (!File.Exists(BootScenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                var bootstrap = new GameObject("GameBootstrap");
                bootstrap.AddComponent<GameBootstrap>();
                SceneManager.MoveGameObjectToScene(bootstrap, scene);
                EditorSceneManager.SaveScene(scene, BootScenePath);
            }
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != BootScenePath).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(BootScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
