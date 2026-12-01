using System.IO;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace RoomError.EditorTools
{
    /// <summary>
    /// Reproducible project setup and Android build. Everything (scene, prefab, materials, icon, player settings)
    /// is generated from code so the project can be rebuilt headlessly:
    ///   Unity -batchmode -quit -projectPath . -buildTarget Android -executeMethod RoomError.EditorTools.RoomErrorSetup.CI
    /// </summary>
    public static class RoomErrorSetup
    {
        const string Root = "Assets/RoomError";
        const string ScenePath = Root + "/Scenes/Main.unity";
        const string MatDir = Root + "/Resources/Materials";
        public const string ApkPath = "Builds/ROOM_ERROR.apk";
        public const int VersionCode = 1;

        [MenuItem("ROOM ERROR/Setup Project")]
        public static void Setup()
        {
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory(Root + "/Scenes");
            Directory.CreateDirectory(Root + "/Art");
            ConfigurePlayer();
            ConfigureUrp();
            var mats = CreateMaterials();
            var planePrefab = CreatePlanePrefab(mats.plane, mats.line);
            CreateScene(planePrefab);
            AssetDatabase.SaveAssets();
            Debug.Log("[ROOM//ERROR] Setup complete.");
        }

        [MenuItem("ROOM ERROR/Build Android APK")]
        public static void BuildAndroid()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            EditorUserBuildSettings.buildAppBundle = false;
            Directory.CreateDirectory("Builds");
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = ApkPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(opts);
            var s = report.summary;
            Debug.Log($"[ROOM//ERROR] Build {s.result}: {s.totalSize / (1024f * 1024f):0.0} MB, {s.totalErrors} errors, {s.totalTime.TotalSeconds:0}s -> {ApkPath}");
            if (s.result != BuildResult.Succeeded && Application.isBatchMode) EditorApplication.Exit(1);
        }

        /// <summary>
        /// Point Unity's GI cache at the project Library. Some locked-down machines cannot write to
        /// AppData/LocalLow, which floods the log (and fails PlayMode tests) with GICache errors.
        /// </summary>
        public static void UseProjectGiCache()
        {
            var path = Path.GetFullPath("Library/GiCache").Replace(Path.DirectorySeparatorChar, '/');
            Directory.CreateDirectory(path);
            EditorPrefs.SetBool("GICacheEnableCustomPath", true);
            EditorPrefs.SetString("GICacheFolder", path);
            Debug.Log("[ROOM//ERROR] GI cache -> " + path);
        }

        /// <summary>Headless entry point: setup + build.</summary>
        public static void CI()
        {
            Setup();
            BuildAndroid();
        }

        // ------------------------------------------------------------------ player

        static void ConfigurePlayer()
        {
            PlayerSettings.companyName = "ROOM ERROR Team";
            PlayerSettings.productName = "ROOM//ERROR";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.roomerror.game");
            PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.Android.bundleVersionCode = VersionCode;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.backgroundColor = new Color(0.95f, 0.93f, 0.9f);
            PlayerSettings.Android.renderOutsideSafeArea = false;
            PlayerSettings.Android.optimizedFramePacing = true;
            PlayerSettings.stripEngineCode = true;

            var icon = CreateIcon();
            if (icon != null) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
        }

        static Texture2D CreateIcon()
        {
            const int n = 512;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var paper = new Color(0.95f, 0.93f, 0.90f); var ink = new Color(0.14f, 0.15f, 0.18f);
            var blue = new Color(0.18f, 0.36f, 0.66f); var orange = new Color(0.91f, 0.35f, 0.17f);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    var c = paper;
                    // floor-plan grid
                    if (x % 64 < 3 || y % 64 < 3) c = Color.Lerp(paper, blue, 0.25f);
                    // room outline
                    bool outline = (x > 64 && x < 448 && y > 64 && y < 448) && (x < 84 || x > 428 || y < 84 || y > 428);
                    if (outline) c = ink;
                    // an L-shaped sofa (the conjoined one)
                    if ((x > 120 && x < 330 && y > 120 && y < 220) || (x > 120 && x < 220 && y > 120 && y < 330)) c = blue;
                    // the double slash, slightly too large and slightly wrong
                    float d1 = (x - 300) - (y - 250) * 0.55f, d2 = (x - 360) - (y - 250) * 0.55f;
                    if (y > 230 && y < 470 && ((d1 > 0 && d1 < 34) || (d2 > 0 && d2 < 34))) c = orange;
                    t.SetPixel(x, y, c);
                }
            t.Apply();
            string path = Root + "/Art/Icon.png";
            File.WriteAllBytes(path, t.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void ConfigureUrp()
        {
            foreach (var path in new[] { "Assets/Settings/Mobile_RPAsset.asset", "Assets/Settings/PC_RPAsset.asset" })
            {
                var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
                if (asset == null) continue;
                var so = new SerializedObject(asset);
                void Set(string name, int v) { var p = so.FindProperty(name); if (p != null) p.intValue = v; }
                void SetF(string name, float v) { var p = so.FindProperty(name); if (p != null) p.floatValue = v; }
                void SetB(string name, bool v) { var p = so.FindProperty(name); if (p != null) p.boolValue = v; }
                SetF("m_ShadowDistance", 8f);
                Set("m_MainLightShadowmapResolution", 2048);
                SetB("m_MainLightShadowsSupported", true);
                SetB("m_SoftShadowsSupported", true);
                Set("m_MSAA", 4);
                SetF("m_RenderScale", 1f);
                SetB("m_SupportsHDR", false);
                Set("m_ShadowCascadeCount", 1);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
            }
        }

        // ------------------------------------------------------------------ assets

        static Material SaveMat(string name, Shader shader, System.Action<Material> init)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            init?.Invoke(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        static (Material plane, Material line) CreateMaterials()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var unlit = Shader.Find("RoomError/Unlit");
            var ghost = Shader.Find("RoomError/Ghost");
            var planeShader = Shader.Find("RoomError/ARPlane");
            SaveMat("RE_Lit", lit, m => { m.SetFloat("_Smoothness", 0.3f); m.SetColor("_BaseColor", Color.white); });
            SaveMat("RE_Unlit", unlit, m => m.SetColor("_BaseColor", Color.white));
            SaveMat("RE_Ghost", ghost, m => m.SetColor("_BaseColor", new Color(0.24f, 0.86f, 0.52f, 0.32f)));
            var plane = SaveMat("RE_Plane", planeShader, m => { m.SetColor("_GridColor", new Color(0.55f, 0.75f, 1f, 1f)); m.SetFloat("_ShadowStrength", 0.55f); });
            var line = SaveMat("RE_PlaneLine", unlit, m => m.SetColor("_BaseColor", new Color(0.56f, 0.70f, 0.91f, 0.7f)));
            return (plane, line);
        }

        static GameObject CreatePlanePrefab(Material planeMat, Material lineMat)
        {
            string path = Root + "/Resources/RE_ARPlane.prefab";
            var go = new GameObject("RE_ARPlane");
            go.AddComponent<ARPlane>();
            go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = planeMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = lineMat;
            lr.widthMultiplier = 0.004f;
            lr.loop = true;
            lr.useWorldSpace = false;
            lr.numCornerVertices = 0;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            go.AddComponent<ARPlaneMeshVisualizer>();
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        // ------------------------------------------------------------------ scene

        static void CreateScene(GameObject planePrefab)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var sessionGo = new GameObject("AR Session");
            var session = sessionGo.AddComponent<ARSession>();
            session.attemptUpdate = true;
            sessionGo.AddComponent<ARInputManager>();

            var originGo = new GameObject("XR Origin");
            var origin = originGo.AddComponent<XROrigin>();
            var offset = new GameObject("Camera Offset");
            offset.transform.SetParent(originGo.transform, false);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(offset.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 40f;
            camGo.AddComponent<AudioListener>();
            var camMgr = camGo.AddComponent<ARCameraManager>();
            camMgr.requestedLightEstimation = LightEstimation.AmbientIntensity | LightEstimation.AmbientColor |
                                              LightEstimation.MainLightDirection | LightEstimation.MainLightIntensity |
                                              LightEstimation.AmbientSphericalHarmonics;
            // Autofocus: sharper close-ups for tabletop ROOMFIT. (Fixed focus was tried on the test phone and did not
            // reduce ARCore's pose resets.)
            camMgr.autoFocusRequested = true;
            camGo.AddComponent<ARCameraBackground>();
            var occ = camGo.AddComponent<AROcclusionManager>();
            occ.requestedEnvironmentDepthMode = EnvironmentDepthMode.Disabled; // modes request Medium when they want it
            occ.environmentDepthTemporalSmoothingRequested = true;
            occ.requestedOcclusionPreferenceMode = OcclusionPreferenceMode.PreferEnvironmentOcclusion;

            var tpd = camGo.AddComponent<TrackedPoseDriver>();
            var pos = new InputAction("Position", InputActionType.Value, expectedControlType: "Vector3");
            pos.AddBinding("<XRHMD>/centerEyePosition");
            pos.AddBinding("<HandheldARInputDevice>/devicePosition");
            var rot = new InputAction("Rotation", InputActionType.Value, expectedControlType: "Quaternion");
            rot.AddBinding("<XRHMD>/centerEyeRotation");
            rot.AddBinding("<HandheldARInputDevice>/deviceRotation");
            tpd.positionInput = new InputActionProperty(pos);
            tpd.rotationInput = new InputActionProperty(rot);
            tpd.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
            tpd.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;

            var urpCam = camGo.GetComponent<UniversalAdditionalCameraData>();
            if (urpCam == null) urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = false;
            urpCam.renderShadows = true;

            origin.Camera = cam;
            origin.CameraFloorOffsetObject = offset;
            var planes = originGo.AddComponent<ARPlaneManager>();
            planes.planePrefab = planePrefab;
            planes.requestedDetectionMode = PlaneDetectionMode.Horizontal | PlaneDetectionMode.Vertical;
            var raycasts = originGo.AddComponent<ARRaycastManager>();
            var anchors = originGo.AddComponent<ARAnchorManager>();

            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.7f;
            light.intensity = 1.1f;
            light.color = new Color(1f, 0.97f, 0.92f);
            lightGo.transform.rotation = Quaternion.Euler(58, -35, 0);
            var est = lightGo.AddComponent<LightEstimator>();
            est.CameraManager = camMgr;
            est.MainLight = light;

            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();

            var volGo = new GameObject("Global Volume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;

            var gameGo = new GameObject("ROOM//ERROR");
            var ar = gameGo.AddComponent<ARServices>();
            ar.Session = session; ar.Origin = origin; ar.Planes = planes; ar.Raycasts = raycasts; ar.Anchors = anchors;
            ar.CameraManager = camMgr; ar.Occlusion = occ; ar.Cam = cam;
            var game = gameGo.AddComponent<Game>();
            game.AR = ar; game.LightEstimator = est; game.MainLight = light; game.Volume = vol;

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.62f, 0.62f, 0.64f);
            RenderSettings.fog = false;

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }
    }
}
