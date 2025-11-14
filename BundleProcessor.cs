using AssetsTools.NET;
using AssetsTools.NET.Extra;

namespace AssetBundleCLI;

/// <summary>
/// AssetBundle处理核心类，提供压缩、解压、导出、导入等功能
/// </summary>
public class BundleProcessor
{
    /// <summary>
    /// 解压AssetBundle文件
    /// </summary>
    /// <param name="inputPath">输入Bundle文件路径</param>
    /// <param name="outputPath">输出解压后的文件路径（null表示仅在内存中处理）</param>
    /// <returns>解压后的AssetBundleFile对象</returns>
    public static AssetBundleFile DecompressBundle(string inputPath, string? outputPath = null)
    {
        if (!File.Exists(inputPath))
        {
            throw new FileNotFoundException($"文件不存在: {inputPath}");
        }

        Console.WriteLine($"正在读取Bundle文件: {inputPath}");
        
        using Stream inputStream = File.OpenRead(inputPath);
        AssetsFileReader reader = new AssetsFileReader(inputStream);
        
        AssetBundleFile bundle = new AssetBundleFile();
        bundle.Read(reader);

        // 检查是否需要解压
        if (bundle.Header.GetCompressionType() != 0)
        {
            Console.WriteLine($"检测到压缩类型: {bundle.Header.GetCompressionType()}");
            Console.WriteLine("正在解压...");

            Stream outputStream;
            if (outputPath == null)
            {
                outputStream = new MemoryStream();
            }
            else
            {
                outputStream = File.Open(outputPath, FileMode.Create, FileAccess.ReadWrite);
            }

            AssetsFileWriter writer = new AssetsFileWriter(outputStream);
            bundle.Unpack(writer);
            
            outputStream.Position = 0;
            inputStream.Close();

            // 重新读取解压后的数据
            reader = new AssetsFileReader(outputStream);
            bundle = new AssetBundleFile();
            bundle.Read(reader);

            Console.WriteLine("解压完成!");
        }
        else
        {
            Console.WriteLine("Bundle未压缩，无需解压。");
        }

        return bundle;
    }

    /// <summary>
    /// 压缩AssetBundle文件
    /// </summary>
    /// <param name="inputPath">输入Bundle文件路径</param>
    /// <param name="outputPath">输出压缩后的文件路径</param>
    /// <param name="compressionType">压缩类型(LZ4/LZMA)</param>
    public static void CompressBundle(string inputPath, string outputPath, AssetBundleCompressionType compressionType)
    {
        if (!File.Exists(inputPath))
        {
            throw new FileNotFoundException($"文件不存在: {inputPath}");
        }

        Console.WriteLine($"正在读取Bundle文件: {inputPath}");
        
        using FileStream inputStream = File.OpenRead(inputPath);
        AssetsFileReader reader = new AssetsFileReader(inputStream);
        
        AssetBundleFile bundle = new AssetBundleFile();
        bundle.Read(reader);

        Console.WriteLine($"正在压缩为 {compressionType} 格式...");
        
        using FileStream outputStream = File.Open(outputPath, FileMode.Create);
        using AssetsFileWriter writer = new AssetsFileWriter(outputStream);
        
        bundle.Pack(reader, writer, compressionType);
        
        Console.WriteLine($"压缩完成! 输出文件: {outputPath}");
    }

    /// <summary>
    /// 批量导出Bundle中的所有文件
    /// </summary>
    /// <param name="bundlePath">Bundle文件路径</param>
    /// <param name="outputDir">输出目录</param>
    /// <param name="keepNames">是否保持原始文件名（否则会添加bundle名称前缀）</param>
    public static void ExportAllFiles(string bundlePath, string outputDir, bool keepNames = false)
    {
        if (!File.Exists(bundlePath))
        {
            throw new FileNotFoundException($"文件不存在: {bundlePath}");
        }

        if (!Directory.Exists(outputDir))
        {
            Directory.CreateDirectory(outputDir);
        }

        Console.WriteLine($"正在导出Bundle: {bundlePath}");
        
        // 先解压（如果需要）
        AssetBundleFile bundle = DecompressBundle(bundlePath);
        
        int entryCount = bundle.BlockAndDirInfo.DirectoryInfos.Length;
        Console.WriteLine($"发现 {entryCount} 个文件");

        for (int i = 0; i < entryCount; i++)
        {
            var dirInfo = bundle.BlockAndDirInfo.DirectoryInfos[i];
            string name = dirInfo.Name;
            
            byte[] data = BundleHelper.LoadAssetDataFromBundle(bundle, i);
            
            string outputName;
            if (keepNames)
            {
                outputName = Path.Combine(outputDir, name);
            }
            else
            {
                string bundleName = Path.GetFileName(bundlePath);
                outputName = Path.Combine(outputDir, $"{bundleName}_{name}");
            }

            // 创建子目录（如果名称中包含路径）
            string? directory = Path.GetDirectoryName(outputName);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            Console.WriteLine($"  [{i + 1}/{entryCount}] 导出: {name}");
            File.WriteAllBytes(outputName, data);
        }

        bundle.Close();
        Console.WriteLine("导出完成!");
    }

    /// <summary>
    /// 批量导入文件到Bundle
    /// </summary>
    /// <param name="bundlePath">原始Bundle文件路径</param>
    /// <param name="importDir">导入文件所在目录</param>
    /// <param name="outputPath">输出的新Bundle文件路径</param>
    public static void ImportAllFiles(string bundlePath, string importDir, string outputPath)
    {
        if (!File.Exists(bundlePath))
        {
            throw new FileNotFoundException($"文件不存在: {bundlePath}");
        }

        if (!Directory.Exists(importDir))
        {
            throw new DirectoryNotFoundException($"目录不存在: {importDir}");
        }

        Console.WriteLine($"正在读取Bundle: {bundlePath}");
        
        AssetBundleFile bundle = DecompressBundle(bundlePath);
        
        List<BundleReplacer> replacers = new List<BundleReplacer>();
        List<Stream> streams = new List<Stream>();

        int entryCount = bundle.BlockAndDirInfo.DirectoryInfos.Length;
        int importedCount = 0;

        for (int i = 0; i < entryCount; i++)
        {
            string name = bundle.BlockAndDirInfo.DirectoryInfos[i].Name;
            string bundleName = Path.GetFileName(bundlePath);
            string matchName = Path.Combine(importDir, $"{bundleName}_{name}");

            if (File.Exists(matchName))
            {
                Console.WriteLine($"  导入: {name}");
                FileStream fs = File.OpenRead(matchName);
                long length = fs.Length;
                replacers.Add(new BundleReplacerFromStream(name, name, true, fs, 0, length));
                streams.Add(fs);
                importedCount++;
            }
        }

        Console.WriteLine($"共导入 {importedCount} 个文件");
        Console.WriteLine($"正在写入新Bundle: {outputPath}");

        using (FileStream outputStream = File.Open(outputPath, FileMode.Create))
        using (AssetsFileWriter writer = new AssetsFileWriter(outputStream))
        {
            bundle.Write(writer, replacers);
        }

        foreach (Stream stream in streams)
        {
            stream.Close();
        }

        bundle.Close();
        Console.WriteLine("导入完成!");
    }

    /// <summary>
    /// 获取Bundle信息
    /// </summary>
    /// <param name="bundlePath">Bundle文件路径</param>
    public static void PrintBundleInfo(string bundlePath)
    {
        if (!File.Exists(bundlePath))
        {
            throw new FileNotFoundException($"文件不存在: {bundlePath}");
        }

        using FileStream stream = File.OpenRead(bundlePath);
        AssetsFileReader reader = new AssetsFileReader(stream);
        
        AssetBundleFile bundle = new AssetBundleFile();
        bundle.Read(reader);

        Console.WriteLine("\n=== AssetBundle 信息 ===");
        Console.WriteLine($"文件路径: {bundlePath}");
        Console.WriteLine($"文件大小: {new FileInfo(bundlePath).Length / 1024.0:F2} KB");
        Console.WriteLine($"引擎版本: {bundle.Header.EngineVersion}");
        Console.WriteLine($"Bundle版本: {bundle.Header.Version}");
        Console.WriteLine($"压缩类型: {bundle.Header.GetCompressionType()}");
        
        if (bundle.Header.GetCompressionType() != 0)
        {
            Console.WriteLine($"是否压缩: 是");
        }
        else
        {
            Console.WriteLine($"是否压缩: 否");
        }

        Console.WriteLine($"\n文件列表 (共 {bundle.BlockAndDirInfo.DirectoryInfos.Length} 个):");
        for (int i = 0; i < bundle.BlockAndDirInfo.DirectoryInfos.Length; i++)
        {
            var dirInfo = bundle.BlockAndDirInfo.DirectoryInfos[i];
            Console.WriteLine($"  [{i}] {dirInfo.Name} ({dirInfo.DecompressedSize / 1024.0:F2} KB)");
        }

        bundle.Close();
    }
}
