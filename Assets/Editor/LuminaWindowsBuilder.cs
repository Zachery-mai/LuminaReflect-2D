// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Lumina.Editor
{
    /// <summary>一键构建 Windows 64 位独立可执行包（含自动保留 Shader、清理调试冗余目录与自动打包 .zip 方便分发）。</summary>
    public static class LuminaWindowsBuilder
    {
        private const string MenuPath = "Tools/LuminaReflect/3. Build Windows Standalone (.exe + .zip)";
        private const string BuildFolderName = "LuminaReflect2D_Win64";
        private const string ExeName = "LuminaReflect2D.exe";

        private static readonly string[] RequiredScenes = {
            "Assets/Scenes/MainMenu.unity",
            "Assets/Scenes/Gameplay.unity",
            "Assets/Scenes/AlgorithmLab.unity"
        };

        private static readonly string[] RequiredShaderAssets = {
            "Assets/Shaders/LaserBeam2D.shader",
            "Assets/Shaders/AstralBackdrop2D.shader"
        };

        [MenuItem(MenuPath, true)]
        private static bool CanBuild() => !EditorApplication.isPlayingOrWillChangePlaymode && !BuildPipeline.isBuildingPlayer;

        [MenuItem(MenuPath)]
        public static void BuildWindowsRelease()
        {
            EnsureAlwaysIncludedShaders();
            EnsureBuildScenes();
            ConfigureStandalonePlayerSettings();

            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string buildsRoot = Path.Combine(projectRoot, "Builds");
            string outputDir = Path.Combine(buildsRoot, BuildFolderName);
            string exePath = Path.Combine(outputDir, ExeName);
            string zipPath = Path.Combine(buildsRoot, BuildFolderName + ".zip");

            Directory.CreateDirectory(buildsRoot);
            if (Directory.Exists(outputDir)) Directory.Delete(outputDir, true);
            Directory.CreateDirectory(outputDir);

            var options = new BuildPlayerOptions {
                scenes = RequiredScenes,
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                string msg = $"Windows 独立包构建失败：{report.summary.result}（错误数 {report.summary.totalErrors}）";
                Debug.LogError(msg);
                if (!Application.isBatchMode) EditorUtility.DisplayDialog("LuminaReflect 2D 打包失败", msg, "确定");
                return;
            }

            // 清理体积较大且无需分发的 DoNotShip 调试目录
            foreach (string dir in Directory.GetDirectories(outputDir, "*_DoNotShip", SearchOption.TopDirectoryOnly))
                Directory.Delete(dir, true);

            WriteReadme(outputDir);

            if (File.Exists(zipPath)) File.Delete(zipPath);
            ZipFile.CreateFromDirectory(outputDir, zipPath, System.IO.Compression.CompressionLevel.Optimal, includeBaseDirectory: true);

            double zipMb = new FileInfo(zipPath).Length / (1024.0 * 1024.0);
            string doneMsg = $"打包完成！\n\n可直接运行：{exePath}\n可直接发送给他人：{zipPath}（约 {zipMb:F1} MB）\n\n提示：发送给别人时请发送整个 .zip 压缩包，对方解压后双击 {ExeName} 即可直接运行，无需安装 Unity。";
            Debug.Log("LuminaReflect 2D | " + doneMsg.Replace("\n", " "));
            if (!Application.isBatchMode)
            {
                EditorUtility.RevealInFinder(zipPath);
                EditorUtility.DisplayDialog("LuminaReflect 2D 打包成功", doneMsg, "太好了");
            }
        }

        /// <summary>强制将运行时 Shader.Find 使用的全部着色器加入 AlwaysIncludedShaders，防止独立包出现粉红材质。</summary>
        private static void EnsureAlwaysIncludedShaders()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (assets == null || assets.Length == 0) return;
            var graphics = new SerializedObject(assets[0]);
            var included = graphics.FindProperty("m_AlwaysIncludedShaders");
            if (included == null) return;

            void Retain(Shader shader)
            {
                if (!shader) return;
                for (int i = 0; i < included.arraySize; i++)
                    if (included.GetArrayElementAtIndex(i).objectReferenceValue == shader) return;
                included.GetArrayElementAtIndex(included.arraySize++).objectReferenceValue = shader;
            }

            foreach (string path in RequiredShaderAssets)
                Retain(AssetDatabase.LoadAssetAtPath<Shader>(path));
            Retain(Shader.Find("Sprites/Default"));

            graphics.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssetIfDirty(graphics.targetObject);
        }

        private static void EnsureBuildScenes()
        {
            foreach (string scene in RequiredScenes)
                if (!File.Exists(Path.Combine(Directory.GetParent(Application.dataPath).FullName, scene)))
                    throw new InvalidOperationException("缺少场景文件：" + scene + "，请先运行 Tools/LuminaReflect/1. Setup Project & Build All Scenes");

            EditorBuildSettings.scenes = RequiredScenes.Select(s => new EditorBuildSettingsScene(s, true)).ToArray();
        }

        private static void ConfigureStandalonePlayerSettings()
        {
            PlayerSettings.companyName = "LuminaTeam";
            PlayerSettings.productName = "LuminaReflect2D";
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.allowFullscreenSwitch = true;
            PlayerSettings.runInBackground = true;
        }

        private static void WriteReadme(string outputDir)
        {
            var sb = new StringBuilder();
            sb.AppendLine("《光迹解谜 LuminaReflect 2D》Windows 独立运行版");
            sb.AppendLine("============================================");
            sb.AppendLine("1. 请先完整解压本压缩包，切勿只单独拷贝 .exe 文件。");
            sb.AppendLine("2. 双击 LuminaReflect2D.exe 即可直接运行，无需安装 Unity。");
            sb.AppendLine("3. 快捷键：");
            sb.AppendLine("   - Alt + Enter：全屏 / 窗口模式切换");
            sb.AppendLine("   - 左键拖拽 / 滚轮 / Q E：移动与旋转光学元件（按住 Shift 精调 0.5°）");
            sb.AppendLine("   - Tab：光学原理数学叠加视图（法线/入射角/反射角/折射角）");
            sb.AppendLine("   - F1：实时性能遥测 | Ctrl+Z / Ctrl+Y：撤销/重做 | R：重置本关");
            File.WriteAllText(Path.Combine(outputDir, "运行说明.txt"), sb.ToString(), Encoding.UTF8);
        }
    }
}
