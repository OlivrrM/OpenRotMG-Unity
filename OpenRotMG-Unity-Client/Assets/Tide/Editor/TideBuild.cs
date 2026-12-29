using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using System;
using System.IO;

namespace Tide {
    public static class TideBuild {
        const string StartScene = "Assets/Tide/Harbour.unity";
        // Local development only. Replace this with the assigned ID for any production build.
        const string LocalTitle = "4C54D7A9";

        static void Axis(SerializedProperty axes, string name, int number, bool invert) {
            for (int i = 0; i < axes.arraySize; i++)
                if (axes.GetArrayElementAtIndex(i).FindPropertyRelative("m_Name").stringValue == name) return;
            int n = axes.arraySize++;
            SerializedProperty a = axes.GetArrayElementAtIndex(n);
            foreach (string field in new string[] { "descriptiveName", "descriptiveNegativeName", "negativeButton",
                    "positiveButton", "altNegativeButton", "altPositiveButton" })
                a.FindPropertyRelative(field).stringValue = "";
            a.FindPropertyRelative("m_Name").stringValue = name;
            a.FindPropertyRelative("gravity").floatValue = 0;
            a.FindPropertyRelative("dead").floatValue = 0;
            a.FindPropertyRelative("sensitivity").floatValue = 1;
            a.FindPropertyRelative("snap").boolValue = false;
            a.FindPropertyRelative("invert").boolValue = invert;
            a.FindPropertyRelative("type").intValue = 2;
            a.FindPropertyRelative("axis").intValue = number - 1;
            a.FindPropertyRelative("joyNum").intValue = 0;
        }

        [MenuItem("OpenRotMG-Unity/Prepare project")]
        public static void Prepare() {
            if (!Application.unityVersion.StartsWith("5.4.1f1"))
                throw new InvalidOperationException("Open this project in Unity 5.4.1f1.");
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-batchmode") < 0 && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSettings.externalVersionControl = "Visible Meta Files";
            var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/InputManager.asset")[0]);
            var axes = settings.FindProperty("m_Axes");
            Axis(axes,"TideLX",1,false); Axis(axes,"TideLY",2,false);
            Axis(axes,"TideRX",4,false); Axis(axes,"TideRY",5,false);
            Axis(axes,"TideDX",6,false); Axis(axes,"TideDY",7,true);
            Axis(axes,"TideLT",9,false); Axis(axes,"TideRT",10,false);
            settings.ApplyModifiedProperties();
            WindowsIcon();
            PlayerSettings.companyName = Harbour.GameName;
            PlayerSettings.productName = Harbour.GameName;
            if (String.IsNullOrEmpty(PlayerSettings.xboxTitleId))
                PlayerSettings.xboxTitleId = LocalTitle;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.defaultIsFullScreen = false;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.displayResolutionDialog = ResolutionDialogSetting.Disabled;
            PlayerSettings.apiCompatibilityLevel = ApiCompatibilityLevel.NET_2_0;
            if (!File.Exists(StartScene)) {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                GameObject root = new GameObject(Harbour.GameName);
                root.AddComponent<Harbour>();
                if (!EditorSceneManager.SaveScene(scene, StartScene)) throw new IOException("Cannot save launch scene.");
            } else {
                var scene=EditorSceneManager.OpenScene(StartScene,OpenSceneMode.Single);
                foreach(GameObject root in scene.GetRootGameObjects()) {
                    if(root.GetComponent<Harbour>()==null || root.name==Harbour.GameName) continue;
                    root.name=Harbour.GameName;
                    if(!EditorSceneManager.SaveScene(scene,StartScene)) throw new IOException("Cannot update launch scene.");
                    break;
                }
            }
            EditorBuildSettings.scenes = new EditorBuildSettingsScene[] { new EditorBuildSettingsScene(StartScene, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("TIDE ready. Scene and controller axes saved.");
        }

        static void WindowsIcon() {
            const string path="Assets/Tide/Editor/WindowsIcon.png";
            var icon=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if(icon==null) throw new IOException("Missing Windows icon at "+path);
            // Unity 5 generates the embedded multi-resolution icon from these slots.
            PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown,new Texture2D[]{icon});
            int[] sizes=PlayerSettings.GetIconSizesForTargetGroup(BuildTargetGroup.Standalone);
            if(sizes.Length>0) {
                Texture2D[] images=new Texture2D[sizes.Length];
                for(int i=0;i<sizes.Length;i++) images[i]=icon;
                PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Standalone,images);
            }
            Debug.Log("TIDE Windows icon "+icon.width+" x "+icon.height+" slots "+sizes.Length);
        }
        [MenuItem("OpenRotMG-Unity/Build Windows")]
        public static void Windows() { Build(BuildTarget.StandaloneWindows, "Windows/"+Harbour.GameName+".exe"); }
        [MenuItem("OpenRotMG-Unity/Build Windows x64")]
        public static void Windows64() { Build(BuildTarget.StandaloneWindows64, "Windows64/"+Harbour.GameName+".exe"); }
        [MenuItem("OpenRotMG-Unity/Build WebGL")]
        public static void Web() {
            var settings=new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            var memory=settings.FindProperty("webGLMemorySize");
            if(memory!=null) memory.intValue=256;
            var exceptions=settings.FindProperty("webGLExceptionSupport");
            if(exceptions!=null)exceptions.intValue=1; // Allow invalid Workshop imports to be caught.
            settings.ApplyModifiedProperties();
            Build(BuildTarget.WebGL,"Web");
        }
        public static void Targets() {
            // Unity 5.4 keeps the two checks used by its Build Settings window internal.
            var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static;
            var installed=typeof(BuildPipeline).GetMethod("IsBuildTargetSupported",flags);
            var licensed=typeof(BuildPipeline).GetMethod("LicenseCheck",flags);
            foreach(BuildTarget t in Enum.GetValues(typeof(BuildTarget))) {
                if((int)t<0) continue;
                BuildTargetGroup group=BuildPipeline.GetBuildTargetGroup(t);
                if(group==BuildTargetGroup.Unknown) continue;
                bool available=(bool)installed.Invoke(null,new object[]{group,t});
                bool allowed=(bool)licensed.Invoke(null,new object[]{t});
                Debug.Log("TIDE target "+t+" installed="+available+" licensed="+allowed);
            }
            Debug.Log("TIDE ready");
        }
        [MenuItem("OpenRotMG-Unity/Build Xbox 360")]
        public static void ConsoleBuild() {
            if(!File.Exists("Assets/Plugins/TideTls.xex")||!File.Exists("Assets/Plugins/TideTls.def"))
                throw new IOException("Build the console HTTPS plugin with Tools/BuildConsoleTls.py first.");
            Debug.Log("TIDE previous Xbox settings "+ConsoleSettings());
            EditorUserBuildSettings.development=false;
            EditorUserBuildSettings.allowDebugging=false;
            EditorUserBuildSettings.buildScriptsOnly=false;
            EditorUserBuildSettings.xboxBuildSubtarget=XboxBuildSubtarget.Master;
            EditorUserBuildSettings.xboxRunMethod=XboxRunMethod.HDD;
            EditorUserBuildSettings.explicitNullChecks=true;
            CheckConsoleSettings();
            Build(BuildTarget.XBOX360, "Xbox360");
            CheckConsoleSettings();
            if(!File.Exists("../Builds/Xbox360/default.xex"))
                throw new IOException("Missing Master player default.xex");
        }

        static string ConsoleSettings() {
            return EditorUserBuildSettings.xboxBuildSubtarget+" / "+EditorUserBuildSettings.xboxRunMethod
                +" / ExplicitNullChecks="+EditorUserBuildSettings.explicitNullChecks
                +" / ScriptDebugging="+EditorUserBuildSettings.allowDebugging
                +" / ScriptsOnly="+EditorUserBuildSettings.buildScriptsOnly
                +" / Development="+EditorUserBuildSettings.development;
        }

        static void CheckConsoleSettings() {
            Debug.Log("TIDE Xbox settings "+ConsoleSettings());
            if(EditorUserBuildSettings.xboxBuildSubtarget!=XboxBuildSubtarget.Master ||
               EditorUserBuildSettings.xboxRunMethod!=XboxRunMethod.HDD ||
               !EditorUserBuildSettings.explicitNullChecks || EditorUserBuildSettings.allowDebugging ||
               EditorUserBuildSettings.buildScriptsOnly || EditorUserBuildSettings.development)
                throw new InvalidOperationException("Unexpected Xbox build settings.");
        }

        [MenuItem("OpenRotMG-Unity/Build Android")]
        public static void Android() {
            PlayerSettings.bundleIdentifier="org.openrotmg.unityclient";
            if(!File.Exists("Assets/Plugins/Android/LoginKeys.jar")) throw new InvalidOperationException("Run Tools/BuildAndroidLogin.ps1 before building Android in the editor.");
            PlayerSettings.Android.bundleVersionCode=624;
            PlayerSettings.Android.minSdkVersion=AndroidSdkVersions.AndroidApiLevel9;
            PlayerSettings.Android.targetDevice=AndroidTargetDevice.ARMv7;
            PlayerSettings.Android.forceInternetPermission=true;
            PlayerSettings.Android.keystoreName="";
            PlayerSettings.Android.keyaliasName="";
            PlayerSettings.defaultInterfaceOrientation=UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait=true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown=true;
            PlayerSettings.allowedAutorotateToLandscapeLeft=true;
            PlayerSettings.allowedAutorotateToLandscapeRight=true;
            PlayerSettings.use32BitDisplayBuffer=true;
            WindowsIcon();
            Build(BuildTarget.Android,"Android/OpenRotMG-Unity.apk");
        }

        static void Build(BuildTarget target, string output) {
            // All players report the same release regardless of the previous build target.
            PlayerSettings.bundleVersion="0.6.24";
            if (target==BuildTarget.XBOX360 && String.IsNullOrEmpty(PlayerSettings.xboxTitleId))
                PlayerSettings.xboxTitleId=LocalTitle;
            if (!File.Exists(StartScene)) throw new InvalidOperationException("Run OpenRotMG-Unity / Prepare project first.");
            if(target==BuildTarget.StandaloneWindows||target==BuildTarget.StandaloneWindows64) WindowsIcon();
            string path = Path.GetFullPath(Path.Combine("../Builds",output));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string errors = BuildPipeline.BuildPlayer(new string[] { StartScene },path,target,BuildOptions.None);
            if (!String.IsNullOrEmpty(errors)) throw new Exception(errors);
            Debug.Log("TIDE built " + path);
        }
    }
}
