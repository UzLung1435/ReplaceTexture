using AssetsTools.NET;
using AssetBundleCLI;

namespace AssetBundleCLI;

class Program
{
    static void Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        
        if (args.Length == 0)
        {
            PrintHelp();
            return;
        }

        try
        {
            string command = args[0].ToLower();

            switch (command)
            {
                case "info":
                case "i":
                    HandleInfo(args);
                    break;

                case "decompress":
                case "d":
                    HandleDecompress(args);
                    break;

                case "compress":
                case "c":
                    HandleCompress(args);
                    break;

                case "export":
                case "e":
                    HandleExport(args);
                    break;

                case "import":
                case "im":
                    HandleImport(args);
                    break;

                case "export-textures":
                case "et":
                    HandleExportTextures(args);
                    break;

                case "import-textures":
                case "it":
                    HandleImportTextures(args);
                    break;

                case "replace-texture":
                case "rt":
                    HandleReplaceTexture(args);
                    break;

                case "generate-manifest":
                case "gm":
                    HandleGenerateManifest(args);
                    break;

                case "debug-texture":
                case "dt":
                    HandleDebugTexture(args);
                    break;

                case "help":
                case "h":
                case "?":
                    PrintHelp();
                    break;

                default:
                    Console.WriteLine($"未知命令: {command}");
                    Console.WriteLine("使用 'help' 查看帮助信息");
                    break;
            }
        }
        catch (Exception ex)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"\n错误: {ex.Message}");
            Console.ResetColor();
            
            if (args.Contains("--verbose") || args.Contains("-v"))
            {
                Console.WriteLine($"\n详细信息:\n{ex}");
            }
        }
    }

    static void PrintHelp()
    {
        Console.WriteLine(@"
╔══════════════════════════════════════════════════════════╗
║           AssetBundle CLI - 命令行工具               ║
╚══════════════════════════════════════════════════════════╝

用法: AssetBundleCLI <命令> [参数]

命令:
  info (i) <bundle路径>
    - 显示AssetBundle文件信息
    
  decompress (d) <输入路径> [输出路径]
    - 解压AssetBundle文件
    - 如果不指定输出路径，将自动添加 .decomp 后缀
    
  compress (c) <输入路径> <输出路径> [压缩类型]
    - 压缩AssetBundle文件
    - 压缩类型: lz4 (默认) 或 lzma
    
  export (e) <bundle路径> <输出目录> [选项]
    - 导出Bundle中的所有文件
    - 选项:
      --keep-names (-k)  保持原始文件名
      
  import (im) <bundle路径> <导入目录> <输出路径>
    - 将文件导入到新的Bundle中
    
  export-textures (et) <bundle路径> <输出目录>
    - 导出Bundle中的所有纹理为PNG图片
    - 支持Texture2D资源，自动处理resS文件
    
  import-textures (it) <原始bundle> <纹理目录> <输出路径>
    - 从PNG图片重新导入纹理到Bundle
    - 图片文件名格式: 纹理名_PathId.png
    
  replace-texture (rt) <基底bundle> <PNG文件> <输出目录> --id <数字ID>
    - 使用指定PNG替换Bundle中的纹理并生成新文件
    - PNG文件: 单个PNG文件路径（非目录）
    - 输出文件名: ui_jacket_{ID}.ab
    - 自动生成对应的.manifest文件
    
  generate-manifest (gm) <bundle路径> [输出路径]
    - 为AssetBundle生成.manifest文件
    - 如果不指定输出路径，将自动添加 .manifest 后缀
    
  help (h, ?)
    - 显示此帮助信息

选项:
  --verbose (-v)  显示详细错误信息

示例:
  AssetBundleCLI info MyBundle.unity3d
  AssetBundleCLI decompress MyBundle.unity3d
  AssetBundleCLI compress MyBundle.decomp MyBundle_new.unity3d lz4
  AssetBundleCLI export MyBundle.unity3d ./output --keep-names
  AssetBundleCLI import MyBundle.unity3d ./modified ./MyBundle_new.unity3d
  AssetBundleCLI export-textures MyBundle.unity3d ./textures
  AssetBundleCLI import-textures ui_jacket_000017.ab ./textures ./output/ui_jacket_000017_new.ab
  AssetBundleCLI replace-texture ui_jacket_000017.ab repack.png ./output --id 000885
  AssetBundleCLI generate-manifest MyBundle.unity3d

");
    }

    static void HandleInfo(string[] args)
    {
        if (args.Length < 2)
        {
            Console.WriteLine("错误: 缺少Bundle文件路径");
            Console.WriteLine("用法: AssetBundleCLI info <bundle路径>");
            return;
        }

        string bundlePath = args[1];
        BundleProcessor.PrintBundleInfo(bundlePath);
    }

    static void HandleDecompress(string[] args)
    {
        if (args.Length < 2)
        {
            Console.WriteLine("错误: 缺少输入文件路径");
            Console.WriteLine("用法: AssetBundleCLI decompress <输入路径> [输出路径]");
            return;
        }

        string inputPath = args[1];
        string outputPath = args.Length >= 3 ? args[2] : inputPath + ".decomp";

        BundleProcessor.DecompressBundle(inputPath, outputPath);
        Console.WriteLine($"已保存到: {outputPath}");
    }

    static void HandleCompress(string[] args)
    {
        if (args.Length < 3)
        {
            Console.WriteLine("错误: 缺少必要参数");
            Console.WriteLine("用法: AssetBundleCLI compress <输入路径> <输出路径> [压缩类型]");
            return;
        }

        string inputPath = args[1];
        string outputPath = args[2];
        
        AssetBundleCompressionType compressionType = AssetBundleCompressionType.LZ4;
        if (args.Length >= 4)
        {
            string typeArg = args[3].ToLower();
            compressionType = typeArg switch
            {
                "lz4" => AssetBundleCompressionType.LZ4,
                "lzma" => AssetBundleCompressionType.LZMA,
                _ => AssetBundleCompressionType.LZ4
            };
        }

        BundleProcessor.CompressBundle(inputPath, outputPath, compressionType);
    }

    static void HandleExport(string[] args)
    {
        if (args.Length < 3)
        {
            Console.WriteLine("错误: 缺少必要参数");
            Console.WriteLine("用法: AssetBundleCLI export <bundle路径> <输出目录> [--keep-names]");
            return;
        }

        string bundlePath = args[1];
        string outputDir = args[2];
        bool keepNames = args.Contains("--keep-names") || args.Contains("-k");

        BundleProcessor.ExportAllFiles(bundlePath, outputDir, keepNames);
    }

    static void HandleImport(string[] args)
    {
        if (args.Length < 4)
        {
            Console.WriteLine("错误: 缺少必要参数");
            Console.WriteLine("用法: AssetBundleCLI import <bundle路径> <导入目录> <输出路径>");
            return;
        }

        string bundlePath = args[1];
        string importDir = args[2];
        string outputPath = args[3];

        BundleProcessor.ImportAllFiles(bundlePath, importDir, outputPath);
    }

    static void HandleExportTextures(string[] args)
    {
        if (args.Length < 3)
        {
            Console.WriteLine("错误: 缺少必要参数");
            Console.WriteLine("用法: AssetBundleCLI export-textures <bundle路径> <输出目录>");
            return;
        }

        string bundlePath = args[1];
        string outputDir = args[2];
        bool verbose = args.Contains("--verbose") || args.Contains("-v");

        TextureProcessor.ExportTextures(bundlePath, outputDir, verbose);
    }

    static void HandleImportTextures(string[] args)
    {
        if (args.Length < 4)
        {
            Console.WriteLine("错误: 缺少必要参数");
            Console.WriteLine("用法: AssetBundleCLI import-textures <原始bundle> <纹理目录> <输出路径>");
            return;
        }

        string originalBundle = args[1];
        string texturesDir = args[2];
        string outputPath = args[3];

        TextureProcessor.ImportTextures(originalBundle, texturesDir, outputPath);
    }

    static void HandleGenerateManifest(string[] args)
    {
        if (args.Length < 2)
        {
            Console.WriteLine("错误: 缺少Bundle文件路径");
            Console.WriteLine("用法: AssetBundleCLI generate-manifest <bundle路径> [输出路径]");
            return;
        }

        string bundlePath = args[1];
        string? outputPath = args.Length >= 3 ? args[2] : null;

        ManifestGenerator.GenerateManifest(bundlePath, outputPath);
    }

    static void HandleReplaceTexture(string[] args)
    {
        if (args.Length < 4 || !args.Contains("--id"))
        {
            Console.WriteLine("错误: 缺少必要参数");
            Console.WriteLine("用法: AssetBundleCLI replace-texture <基底bundle> <PNG文件> <输出目录> --id <数字ID>");
            Console.WriteLine("  示例: replace-texture ui_jacket_000017.ab repack.png ./output --id 000885");
            return;
        }

        string baseBundle = args[1];
        string pngFile = args[2];
        string outputDir = args[3];
        
        // 查找 --id 参数
        int idIndex = Array.IndexOf(args, "--id");
        if (idIndex == -1 || idIndex + 1 >= args.Length)
        {
            Console.WriteLine("错误: --id 参数缺少值");
            return;
        }
        
        string customId = args[idIndex + 1];
        
        // 验证输入
        if (!File.Exists(baseBundle))
        {
            Console.WriteLine($"错误: 基底Bundle文件不存在: {baseBundle}");
            return;
        }
        
        if (!File.Exists(pngFile))
        {
            Console.WriteLine($"错误: PNG文件不存在: {pngFile}");
            return;
        }
        
        // 创建输出目录
        Directory.CreateDirectory(outputDir);
        
        // 检测是否为 _s 版本的 AB 包
        string baseBundleFileName = Path.GetFileNameWithoutExtension(baseBundle);
        bool isSmallVersion = baseBundleFileName.EndsWith("_s");
        
        // 生成输出文件名和资产名称
        string outputFileName;
        string newAssetName;
        string bundlePathSuffix;
        
        if (isSmallVersion)
        {
            // _s 版本: ui_jacket_{id}_s.ab 和 UI_Jacket_{id}_s
            outputFileName = $"ui_jacket_{customId}_s.ab";
            newAssetName = $"UI_Jacket_{customId}_s";
            bundlePathSuffix = "_s";
        }
        else
        {
            // 普通版本: ui_jacket_{id}.ab 和 UI_Jacket_{id}
            outputFileName = $"ui_jacket_{customId}.ab";
            newAssetName = $"UI_Jacket_{customId}";
            bundlePathSuffix = "";
        }
        
        string outputPath = Path.Combine(outputDir, outputFileName);
        
        Console.WriteLine("╔══════════════════════════════════════════════════════════╗");
        Console.WriteLine("║              替换纹理并生成新Bundle                  ║");
        Console.WriteLine("╚══════════════════════════════════════════════════════════╝");
        Console.WriteLine($"基底Bundle: {Path.GetFileName(baseBundle)}");
        Console.WriteLine($"PNG文件: {Path.GetFileName(pngFile)}");
        Console.WriteLine($"版本类型: {(isSmallVersion ? "小尺寸版(_s)" : "普通版")}");
        Console.WriteLine($"输出文件: {outputFileName}");
        Console.WriteLine($"资产名称: {newAssetName}");
        Console.WriteLine($"数字ID: {customId}");
        Console.WriteLine();
        
        // 创建临时目录存放PNG文件
        string tempDir = Path.Combine(Path.GetTempPath(), $"AssetBundleCLI_Temp_{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(tempDir);
            string tempPngPath = Path.Combine(tempDir, Path.GetFileName(pngFile));
            File.Copy(pngFile, tempPngPath);
            
            // 导入纹理并重命名资产
            TextureProcessor.ImportTextures(baseBundle, tempDir, outputPath, newAssetName);
            
            // 生成manifest
            Console.WriteLine("\n正在生成manifest文件...");
            ManifestGenerator.GenerateManifest(outputPath);
            
            Console.WriteLine("\n✓ 替换完成!");
            var fileInfo = new FileInfo(outputPath);
            Console.WriteLine($"  输出文件: {outputFileName} ({fileInfo.Length / 1024.0:F2} KB)");
            Console.WriteLine($"  Manifest: {outputFileName}.manifest");
        }
        finally
        {
            // 清理临时目录
            if (Directory.Exists(tempDir))
            {
                try
                {
                    Directory.Delete(tempDir, true);
                }
                catch { }
            }
        }
    }

    static void HandleDebugTexture(string[] args)
    {
        if (args.Length < 2)
        {
            Console.WriteLine("错误: 缺少必要参数");
            Console.WriteLine("用法: AssetBundleCLI debug-texture <bundle文件>");
            return;
        }

        string bundlePath = args[1];
        DebugTexture.DumpTextureInfo(bundlePath);
    }
}
