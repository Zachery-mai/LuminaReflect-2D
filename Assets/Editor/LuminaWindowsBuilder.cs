// Module 4: 关卡设计、界面与集成测试 (郝欣康)
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using CompressionLevel = System.IO.Compression.CompressionLevel;

namespace Lumina.Editor
{
    /// <summary>从相同的三个场景构建桌面玩家，生成保留目标平台权限的独立发行包。</summary>
    public static class LuminaWindowsBuilder
    {
        private const string MenuPath = "Tools/LuminaReflect/3. Build Windows Standalone (.exe + .zip)";
        private const string LinuxMenu = "Tools/LuminaReflect/4. Build Linux Standalone";
        private const string MacMenu = "Tools/LuminaReflect/5. Build macOS Standalone (.app + .zip)";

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
        [MenuItem(LinuxMenu, true)]
        [MenuItem(MacMenu, true)]
        private static bool CanBuild() => !EditorApplication.isPlayingOrWillChangePlaymode && !BuildPipeline.isBuildingPlayer;

        /// <summary>在同一场景、着色器和玩家设置下生成 Linux x86-64 桌面版本。</summary>
        [MenuItem(LinuxMenu)]
        public static void BuildLinuxRelease() => BuildRelease(BuildTarget.StandaloneLinux64,
            "LuminaReflect2D_Linux", "LuminaReflect2D.x86_64", "LuminaReflect2D_Linux64.tar.gz");

        [MenuItem(MacMenu)]
        public static void BuildMacRelease() => BuildRelease(BuildTarget.StandaloneOSX,
            "LuminaReflect2D_macOS", "LuminaReflect2D.app", "LuminaReflect2D_macOS.zip");

        [MenuItem(MenuPath)]
        public static void BuildWindowsRelease() => BuildRelease(BuildTarget.StandaloneWindows64,
            "LuminaReflect2D_Win64", "LuminaReflect2D.exe", "LuminaReflect2D_Win64.zip");

        private static void BuildRelease(BuildTarget target,string folder,string player,string archive)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone,target))
                throw new InvalidOperationException("当前编辑器缺少目标平台构建支持：" + target);
            EnsureAlwaysIncludedShaders();
            EnsureBuildScenes();
            ConfigureStandalonePlayerSettings();

            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string buildsRoot = Path.Combine(projectRoot, "Builds");
            string outputDir = Path.Combine(buildsRoot, folder);
            string exePath = Path.Combine(outputDir, player);
            string archivePath = Path.Combine(buildsRoot, archive);

            Directory.CreateDirectory(buildsRoot);
            if (Directory.Exists(outputDir)) Directory.Delete(outputDir, true);
            Directory.CreateDirectory(outputDir);

            var options = new BuildPlayerOptions {
                scenes = RequiredScenes,
                locationPathName = exePath,
                target = target,
                subtarget = (int)StandaloneBuildSubtarget.Player,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                string msg = $"{target} 独立包构建失败：{report.summary.result}（错误数 {report.summary.totalErrors}）";
                Debug.LogError(msg);
                if (!Application.isBatchMode) EditorUtility.DisplayDialog("LuminaReflect 2D 打包失败", msg, "确定");
                throw new InvalidOperationException(msg);
            }

            // 清理体积较大且无需分发的 DoNotShip 调试目录
            foreach (string dir in Directory.GetDirectories(outputDir, "*_DoNotShip", SearchOption.AllDirectories)
                         .OrderByDescending(p => p.Length))
                Directory.Delete(dir, true);

            WriteReadme(outputDir,target);
            string temp=archivePath+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                if (target==BuildTarget.StandaloneLinux64) WriteLinuxTar(outputDir,temp);
                else if (target==BuildTarget.StandaloneOSX) WriteMacZip(outputDir,temp);
                else ZipFile.CreateFromDirectory(outputDir,temp,CompressionLevel.Optimal,true);
                if (File.Exists(archivePath)) File.Replace(temp,archivePath,null);
                else File.Move(temp,archivePath);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
            string doneMsg = $"打包完成！\n玩家：{exePath}\n独立发行包：{archivePath}";
            Debug.Log("LuminaReflect 2D | " + doneMsg.Replace("\n", " "));
            if (!Application.isBatchMode)
            {
                EditorUtility.RevealInFinder(archivePath);
                EditorUtility.DisplayDialog("LuminaReflect 2D 打包成功", doneMsg, "太好了");
            }
        }

        private static string EntryName(string root,string path) =>
            Path.GetFileName(root)+path.Substring(root.Length).Replace('\\','/');

        /// <summary>逐项写 POSIX ustar 头、文件数据与 512 字节对齐填充，再用 gzip 压缩。</summary>
        private static void WriteLinuxTar(string root,string output)
        {
            using var file=File.Create(output);
            using var tar=new GZipStream(file,CompressionLevel.Optimal);
            var padding=new byte[1024];
            foreach (string path in Directory.EnumerateFileSystemEntries(root,"*",SearchOption.AllDirectories).Prepend(root))
            {
                string name=EntryName(root,path);
                bool directory=Directory.Exists(path);
                long size=directory?0:new FileInfo(path).Length;
                var header=new byte[512];
                // ustar 可将长路径在目录分隔符处分到 prefix[155] 和 name[100]。
                if (Encoding.UTF8.GetByteCount(name)>100)
                {
                    int split=name.LastIndexOf('/');
                    while (split>0 && Encoding.UTF8.GetByteCount(name.Substring(0,split))>155)
                        split=name.LastIndexOf('/',split-1);
                    if (split<1) throw new InvalidDataException("路径超过 ustar 限制：" + name);
                    TarText(header,345,155,name.Substring(0,split));
                    name=name.Substring(split+1);
                }
                TarText(header,0,100,name);
                bool executable=directory || path.EndsWith(".x86_64",StringComparison.Ordinal) ||
                    path.EndsWith(".so",StringComparison.Ordinal) || Path.GetFileName(path).Contains(".so.");
                TarOctal(header,100,8,executable?493:420); // 0755 / 0644
                TarOctal(header,108,8,0); TarOctal(header,116,8,0);
                TarOctal(header,124,12,size);
                TarOctal(header,136,12,new DateTimeOffset(File.GetLastWriteTimeUtc(path)).ToUnixTimeSeconds());
                TarText(header,148,8,"        ");
                header[156]=(byte)(directory?'5':'0');
                TarText(header,257,6,"ustar"); TarText(header,263,2,"00");
                TarOctal(header,148,7,header.Sum(b=>(int)b));
                tar.Write(header,0,512);
                if (directory) continue;
                using var input=File.OpenRead(path);
                input.CopyTo(tar);
                tar.Write(padding,0,(int)((512-size%512)%512));
            }
            tar.Write(padding,0,padding.Length);
        }

        private static void TarText(byte[] header,int offset,int width,string value)
        {
            if (Encoding.UTF8.GetByteCount(value)>width) throw new InvalidDataException("ustar 字段过长："+value);
            Encoding.UTF8.GetBytes(value,0,value.Length,header,offset);
        }

        private static void TarOctal(byte[] header,int offset,int width,long value)
        {
            string octal=Convert.ToString(value,8).PadLeft(width-1,'0');
            TarText(header,offset,width-1,octal);
            header[offset+width-1]=0;
        }

        /// <summary>用 Unix 文件类型与权限标记包内条目，使 Windows 编辑器生成的 app 可在 macOS 解压启动。</summary>
        private static void WriteMacZip(string root,string output)
        {
            using var file=File.Create(output);
            long centralStart;
            int count=0;
            using (var zip=new ZipArchive(file,ZipArchiveMode.Create,true,Encoding.UTF8))
            {
                foreach (var path in Directory.EnumerateFileSystemEntries(root,"*",SearchOption.AllDirectories))
                {
                    bool directory=Directory.Exists(path);
                    string name=EntryName(root,path);
                    var entry=zip.CreateEntry(directory?name+"/":name,CompressionLevel.Optimal);
                    bool binary=name.Contains(".app/Contents/MacOS/");
                    int mode=directory?0x41ED:binary?0x81ED:0x81A4; // 040755 / 0100755 / 0100644
                    entry.ExternalAttributes=unchecked(mode<<16) | (directory?0x10:0);
                    using var dest=entry.Open();
                    if (!directory)
                    {
                        using var input=File.OpenRead(path);
                        input.CopyTo(dest);
                    }
                    count++;
                }
                centralStart=file.Position;
            }
            // Windows 的 ZipArchive 将创建系统记为 FAT。解压器只有看到 Unix (3) 才采用高 16 位权限。
            using var reader=new BinaryReader(file,Encoding.UTF8,true);
            file.Position=centralStart;
            for (int i=0;i<count;i++)
            {
                long start=file.Position;
                if (reader.ReadUInt32()!=0x02014b50) throw new InvalidDataException("无效 ZIP 中央目录");
                file.Position=start+5; file.WriteByte(3);
                file.Position=start+28;
                int variable=reader.ReadUInt16()+reader.ReadUInt16()+reader.ReadUInt16();
                file.Position=start+46+variable;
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

            foreach (string path in RequiredShaderAssets)
                LuminaProjectSetup.RetainShader(included, AssetDatabase.LoadAssetAtPath<Shader>(path));
            LuminaProjectSetup.RetainRuntimeShaders(included);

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

        private static void WriteReadme(string outputDir,BuildTarget target)
        {
            var sb = new StringBuilder();
            string platform=target==BuildTarget.StandaloneOSX?"macOS":target==BuildTarget.StandaloneLinux64?"Linux":"Windows";
            sb.AppendLine("《光迹解谜 LuminaReflect 2D》"+platform+" 独立运行版");
            sb.AppendLine("============================================");
            sb.AppendLine("完整解压游戏文件夹，保留所有数据文件和库。");
            if (target==BuildTarget.StandaloneOSX)
            {
                sb.AppendLine("双击 LuminaReflect2D.app。首次打开遇未公证提示，可右键打开；确认来源后也可在解压目录运行 xattr -cr LuminaReflect2D.app。");
                sb.AppendLine("若解压工具丢失执行权限，运行 chmod +x LuminaReflect2D.app/Contents/MacOS/* 后再打开。");
            }
            else sb.AppendLine(target==BuildTarget.StandaloneLinux64 ? "进入解压目录，运行 ./LuminaReflect2D.x86_64" : "双击 LuminaReflect2D.exe 即可运行。");
            sb.AppendLine("基础模式共 12 关。每关任选经典或秘境布局，用任一条光路完成全部目标即可通关。切换布局会重置本关。");
            sb.AppendLine("星穹试炼共 6 关。星穹远征共 8 关，按右侧航行日志操作。可在主菜单进入星系复苏观测台。");
            sb.AppendLine("进入远征的每个航段可以先演练。右下角的「演练」能暂停当前任务并重看，重置不会重复弹出。");
            sb.AppendLine("第 1、2 关可点击目标瞄准。第 3 至 7 关可选择自动封存、冻结从镜、上下翻折或光轨跃迁。");
            sb.AppendLine("第 8 关可手动调镜，也可点「星舰支援」拦截星雷、复现星序、追击弱点。锁定后等金环亮起，点击核心或「反击」。");
            sb.AppendLine("远征的星砂支线可自由跳过。每收集两份星砂，即可在远征星图的「星砂图鉴」中装备一种新尾迹。");
            sb.AppendLine("新手训练营有 9 课，可自由选课。星点瞄准和回响守门均可在右下角打开演练，课程星级独立保存。");
            sb.AppendLine("无尽挑战每组 8 轮，通关后自动保存。六位挑战码可以复现整组题目，换题重开会清空本次连胜。");
            sb.AppendLine("算法实验室有 6 项原理实验和 6 项实战实验，支持光路回放、算法对比和报告导出。");
            sb.AppendLine("关卡编辑器含 6 份蓝图。试玩通关后返回编辑可记录解法，导出 JSON 可保存多个版本。");
            sb.AppendLine("主菜单右侧可进入升维神殿的立体密室、神笔造物的光纤与水滴工坊、动力机关城的物理连锁和暗影潮汐的十二波守望。");
            sb.AppendLine("常用操作");
            sb.AppendLine("   - Alt + Enter：全屏 / 窗口模式切换");
            sb.AppendLine("   - 拖动元件调整位置，拖动白色圆点旋转。选中元件后，滚动滚轮或按 Q / E 旋转，按住 Shift 可微调 0.5°。");
            sb.AppendLine("   - 按 Tab 查看法线、入射角、反射角与折射角。盲射练习与试炼「无光之境」关闭此功能。");
            sb.AppendLine("   - F1：实时性能遥测 | Ctrl+Z / Ctrl+Y：撤销/重做 | R：重置本关");
            File.WriteAllText(Path.Combine(outputDir, "运行说明.txt"), sb.ToString(), Encoding.UTF8);
        }
    }
}
