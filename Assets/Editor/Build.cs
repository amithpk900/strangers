// Builds the game without opening the editor:
//   Unity.exe -batchmode -quit -projectPath <here> -executeMethod Build.Game
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

public class Import : AssetPostprocessor
{
    // The framed pictures hold three inks as red, green and blue: any squeezing would mix them.
    void OnPreprocessTexture()
    {
        if (!assetPath.Contains("/Pictures/")) return;
        var t = (TextureImporter)assetImporter; t.textureCompression = TextureImporterCompression.Uncompressed; t.sRGBTexture = false; t.wrapMode = TextureWrapMode.Clamp; t.npotScale = TextureImporterNPOTScale.None;
    }
    void OnPreprocessAudio()
    {
        var a = (AudioImporter)assetImporter; var s = a.defaultSampleSettings;
        s.loadType = AudioClipLoadType.DecompressOnLoad; s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = 0.7f; s.preloadAudioData = true; a.defaultSampleSettings = s;   // its samples are read when a chapter starts
    }
}

public static class Build
{
    public static void Game()
    {
        PlayerSettings.productName = "Strangers"; PlayerSettings.companyName = "Strangers"; PlayerSettings.colorSpace = ColorSpace.Gamma; PlayerSettings.runInBackground = false;
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow; PlayerSettings.SplashScreen.backgroundColor = new Color32(30, 38, 48, 255); PlayerSettings.SplashScreen.unityLogoStyle = PlayerSettings.SplashScreen.UnityLogoStyle.LightOnDark;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);

        const string theme = "Assets/Ui/Theme.tss", panelAt = "Assets/Ui/Panel.asset", sceneAt = "Assets/Scenes/Strangers.unity";
        Directory.CreateDirectory("Assets/Ui"); Directory.CreateDirectory("Assets/Scenes");
        if (!File.Exists(theme)) { File.WriteAllText(theme, "@import url(\"unity-theme://default\");\n"); AssetDatabase.ImportAsset(theme); }
        var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(panelAt);
        if (panel == null) { panel = ScriptableObject.CreateInstance<PanelSettings>(); AssetDatabase.CreateAsset(panel, panelAt); }
        panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(theme);
        panel.scaleMode = PanelScaleMode.ScaleWithScreenSize; panel.referenceResolution = new Vector2Int(1920, 1080); panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight; panel.match = 1;
        EditorUtility.SetDirty(panel);

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        new GameObject("Game").AddComponent<global::Game>().panel = panel;
        RenderSettings.skybox = null;
        EditorSceneManager.SaveScene(scene, sceneAt);
        AssetDatabase.SaveAssets();

        var report = BuildPipeline.BuildPlayer(new[] { sceneAt }, "Build/Strangers.exe", BuildTarget.StandaloneWindows64, BuildOptions.None);
        Debug.Log($"BUILD {report.summary.result} {report.summary.totalSize / 1e6:0} MB, {report.summary.totalErrors} errors");
        if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
    }
}
