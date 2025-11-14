using AssetsTools.NET;
using AssetsTools.NET.Extra;
using AssetsTools.NET.Texture;
using AssetRipper.TextureDecoder.Rgb;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace AssetBundleCLI;

/// <summary>
/// 纹理处理类 - 从UABEA TexturePlugin提取
/// 处理Texture2D资源的导出和导入
/// </summary>
public class TextureProcessor
{
    /// <summary>
    /// 从AssetBundle导出所有纹理为PNG文件
    /// </summary>
    public static int ExportTextures(string bundlePath, string outputDir, bool verbose = false)
    {
        if (!File.Exists(bundlePath))
        {
            throw new FileNotFoundException($"文件不存在: {bundlePath}");
        }

        if (!Directory.Exists(outputDir))
        {
            Directory.CreateDirectory(outputDir);
        }

        Console.WriteLine($"正在加载Bundle: {bundlePath}");

        AssetsManager am = new AssetsManager();
        
        // 获取classdata.tpk的正确路径
        string exeDir = AppDomain.CurrentDomain.BaseDirectory;
        string classdataPath = Path.Combine(exeDir, "Libs", "classdata.tpk");
        
        Console.WriteLine($"正在加载类型数据库: {classdataPath}");
        
        if (!File.Exists(classdataPath))
        {
            throw new FileNotFoundException($"找不到类型数据库: {classdataPath}");
        }
        
        try
        {
            am.LoadClassPackage(classdataPath);
            Console.WriteLine("类型数据库加载成功");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"加载类型数据库失败: {ex.Message}");
            throw;
        }

        // 加载Bundle
        BundleFileInstance bundleInst = am.LoadBundleFile(bundlePath, true);
        AssetBundleFile bundleFile = bundleInst.file;

        int exportedCount = 0;
        int totalAssets = 0;

        // 遍历Bundle中的所有文件
        foreach (AssetBundleDirectoryInfo dirInfo in bundleFile.BlockAndDirInfo.DirectoryInfos)
        {
            string assetPath = dirInfo.Name;
            
            // 跳过 .resS 文件
            if (assetPath.EndsWith(".resS", StringComparison.OrdinalIgnoreCase))
                continue;

            Console.WriteLine($"\n正在处理: {assetPath}");

            try
            {
                // 从Bundle中加载assets文件
                byte[] assetData = BundleHelper.LoadAssetDataFromBundle(bundleFile, Array.IndexOf(bundleFile.BlockAndDirInfo.DirectoryInfos, dirInfo));
                string memPath = Path.Combine(bundlePath, assetPath);
                
                using MemoryStream ms = new MemoryStream(assetData);
                AssetsFileInstance assetsFileInst = am.LoadAssetsFile(ms, memPath, true);
                assetsFileInst.parentBundle = bundleInst;

                // 加载类型数据库
                string unityVersion = assetsFileInst.file.Metadata.UnityVersion;
                if (unityVersion == "0.0.0")
                {
                    unityVersion = bundleFile.Header.EngineVersion;
                }
                am.LoadClassDatabaseFromPackage(unityVersion);

                // 查找所有Texture2D资源
                var textureInfos = assetsFileInst.file.GetAssetsOfType(AssetClassID.Texture2D);
                totalAssets += textureInfos.Count;

                Console.WriteLine($"  发现 {textureInfos.Count} 个纹理");

                foreach (AssetFileInfo textureInfo in textureInfos)
                {
                    try
                    {
                        AssetTypeValueField baseField = am.GetBaseField(assetsFileInst, textureInfo);
                        TextureFile texFile = TextureFile.ReadTextureFile(baseField);

                        // 跳过0x0纹理
                        if (texFile.m_Width == 0 || texFile.m_Height == 0)
                        {
                            if (verbose)
                                Console.WriteLine($"    跳过空纹理: {texFile.m_Name}");
                            continue;
                        }

                        // 处理StreamData (resS文件)
                        if (!GetResSTexture(texFile, assetsFileInst, bundleFile))
                        {
                            Console.WriteLine($"    ⚠ 无法加载resS数据: {texFile.m_Name}");
                            continue;
                        }

                        // 获取纹理数据
                        byte[] textureData = GetRawTextureBytes(texFile, assetsFileInst);
                        if (textureData == null)
                        {
                            Console.WriteLine($"    ⚠ 无法获取纹理数据: {texFile.m_Name}");
                            continue;
                        }

                        // 导出为PNG
                        string fileName = $"{SanitizeFileName(texFile.m_Name)}.png";
                        string outputPath = Path.Combine(outputDir, fileName);

                        bool success = ExportTextureToPng(
                            textureData, 
                            outputPath, 
                            texFile.m_Width, 
                            texFile.m_Height,
                            (TextureFormat)texFile.m_TextureFormat,
                            assetsFileInst.file.Metadata.TargetPlatform
                        );

                        if (success)
                        {
                            Console.WriteLine($"    ✓ 导出: {fileName} ({texFile.m_Width}x{texFile.m_Height})");
                            exportedCount++;
                        }
                        else
                        {
                            Console.WriteLine($"    ✗ 导出失败: {texFile.m_Name}");
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"    ✗ 错误: {ex.Message}");
                        if (verbose)
                            Console.WriteLine($"       堆栈: {ex.StackTrace}");
                    }
                }

                am.UnloadAssetsFile(assetsFileInst.path);
            }
            catch (Exception ex)
            {
                if (verbose)
                    Console.WriteLine($"  处理失败: {ex.Message}");
            }
        }

        am.UnloadAll();

        Console.WriteLine($"\n导出完成! 成功: {exportedCount}/{totalAssets}");
        return exportedCount;
    }

    /// <summary>
    /// 导出单个纹理为PNG
    /// </summary>
    private static bool ExportTextureToPng(
        byte[] encData, string outputPath, int width, int height,
        TextureFormat format, uint platform)
    {
        try
        {
            Console.WriteLine($"       格式: {format}, 大小: {width}x{height}, 平台: {platform}");
            Console.WriteLine($"       原始数据: {encData.Length} 字节");
            
            // 解码纹理数据
            byte[] decData = DecodeTexture(encData, width, height, format);
            if (decData == null)
            {
                Console.WriteLine($"       解码失败: DecodeTexture返回null");
                return false;
            }

            Console.WriteLine($"       解码数据: {decData.Length} 字节");

            // 创建图像
            using Image<Rgba32> image = Image.LoadPixelData<Rgba32>(decData, width, height);
            
            // 垂直翻转（Unity纹理坐标系转换)
            image.Mutate(i => i.Flip(FlipMode.Vertical));

            // 保存为PNG
            image.SaveAsPng(outputPath);
            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"       导出异常: {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// 从图片文件导入纹理到Bundle
    /// </summary>
    public static void ImportTextures(string originalBundlePath, string texturesDir, string outputBundlePath)
    {
        ImportTextures(originalBundlePath, texturesDir, outputBundlePath, null);
    }

    /// <summary>
    /// 从PNG图片重新导入纹理到AssetBundle (支持重命名)
    /// </summary>
    /// <param name="originalBundlePath">原始Bundle路径</param>
    /// <param name="texturesDir">包含PNG文件的目录</param>
    /// <param name="outputBundlePath">输出Bundle路径</param>
    /// <param name="newAssetName">新的资产名称 (不含扩展名),如果为null则保持原名</param>
    public static void ImportTextures(string originalBundlePath, string texturesDir, string outputBundlePath, string? newAssetName)
    {
        if (!File.Exists(originalBundlePath))
        {
            throw new FileNotFoundException($"原始Bundle文件不存在: {originalBundlePath}");
        }

        if (!Directory.Exists(texturesDir))
        {
            throw new DirectoryNotFoundException($"纹理目录不存在: {texturesDir}");
        }

        Console.WriteLine($"正在加载Bundle: {originalBundlePath}");

        AssetsManager am = new AssetsManager();
        
        // 获取classdata.tpk的正确路径
        string exeDir = AppDomain.CurrentDomain.BaseDirectory;
        string classdataPath = Path.Combine(exeDir, "Libs", "classdata.tpk");
        
        Console.WriteLine($"正在加载类型数据库: {classdataPath}");
        
        if (!File.Exists(classdataPath))
        {
            throw new FileNotFoundException($"找不到类型数据库: {classdataPath}");
        }
        
        try
        {
            am.LoadClassPackage(classdataPath);
            Console.WriteLine("类型数据库加载成功");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"加载类型数据库失败: {ex.Message}");
            throw;
        }

        // 加载Bundle
        BundleFileInstance bundleInst = am.LoadBundleFile(originalBundlePath, true);
        AssetBundleFile bundleFile = bundleInst.file;

        List<BundleReplacer> replacers = new List<BundleReplacer>();
        int modifiedCount = 0;
        
        // 用于存储所有纹理数据以写入resS
        Dictionary<string, List<(long offset, byte[] data)>> resSDataMap = new Dictionary<string, List<(long offset, byte[] data)>>();

        // 遍历Bundle中的所有文件
        foreach (AssetBundleDirectoryInfo dirInfo in bundleFile.BlockAndDirInfo.DirectoryInfos)
        {
            string assetPath = dirInfo.Name;
            
            // 跳过 .resS 文件
            if (assetPath.EndsWith(".resS", StringComparison.OrdinalIgnoreCase))
                continue;

            Console.WriteLine($"\n正在处理: {assetPath}");

            try
            {
                // 从Bundle中加载assets文件
                int dirIndex = Array.IndexOf(bundleFile.BlockAndDirInfo.DirectoryInfos, dirInfo);
                byte[] assetData = BundleHelper.LoadAssetDataFromBundle(bundleFile, dirIndex);
                string memPath = Path.Combine(originalBundlePath, assetPath);
                
                using MemoryStream ms = new MemoryStream(assetData);
                AssetsFileInstance assetsFileInst = am.LoadAssetsFile(ms, memPath, true);
                assetsFileInst.parentBundle = bundleInst;

                // 加载类型数据库
                string unityVersion = assetsFileInst.file.Metadata.UnityVersion;
                if (unityVersion == "0.0.0")
                {
                    unityVersion = bundleFile.Header.EngineVersion;
                }
                am.LoadClassDatabaseFromPackage(unityVersion);

                // 查找所有Texture2D资源
                var textureInfos = assetsFileInst.file.GetAssetsOfType(AssetClassID.Texture2D);
                List<AssetsReplacer> assetsReplacers = new List<AssetsReplacer>();
                bool fileModified = false;

                foreach (AssetFileInfo textureInfo in textureInfos)
                {
                    try
                    {
                        AssetTypeValueField baseField = am.GetBaseField(assetsFileInst, textureInfo);
                        TextureFile texFile = TextureFile.ReadTextureFile(baseField);

                        // 查找对应的PNG文件
                        string textureName = SanitizeFileName(texFile.m_Name);
                        string pngFileName = $"{textureName}.png";
                        string pngPath = Path.Combine(texturesDir, pngFileName);

                        // 如果没有找到精确匹配的文件名,检查目录中是否只有一个PNG文件
                        if (!File.Exists(pngPath))
                        {
                            var pngFiles = Directory.GetFiles(texturesDir, "*.png");
                            if (pngFiles.Length == 1)
                            {
                                // 只有一个PNG文件,使用它
                                pngPath = pngFiles[0];
                                pngFileName = Path.GetFileName(pngPath);
                                Console.WriteLine($"  ✓ 使用唯一PNG文件: {pngFileName} -> {textureName}");
                            }
                            else if (pngFiles.Length == 0)
                            {
                                Console.WriteLine($"    跳过 (未找到文件): {pngFileName}");
                                continue;
                            }
                            else
                            {
                                Console.WriteLine($"    跳过 (未找到文件): {pngFileName}");
                                continue;
                            }
                        }
                        else
                        {
                            Console.WriteLine($"  ✓ 找到替换纹理: {pngFileName}");
                        }

                        // 加载PNG图像
                        using Image<Rgba32> newImage = Image.Load<Rgba32>(pngPath);

                        // 垂直翻转
                        newImage.Mutate(i => i.Flip(FlipMode.Vertical));

                        // 编码纹理 (保持原始BC7格式)
                        TextureFormat format = (TextureFormat)texFile.m_TextureFormat;
                        int mips = 1; // 不生成mipmap
                        int width = newImage.Width;
                        int height = newImage.Height;

                        Console.WriteLine($"    保持原始格式: {format}");

                        byte[] encodedData = EncodeTexture(newImage, format, ref mips);
                        
                        if (encodedData == null)
                        {
                            Console.WriteLine($"    ⚠ 编码失败");
                            continue;
                        }

                        // 如果指定了新的资产名称，更新 m_Name
                        if (!string.IsNullOrEmpty(newAssetName))
                        {
                            baseField["m_Name"].AsString = newAssetName;
                            Console.WriteLine($"    更新资产名称: {textureName} -> {newAssetName}");
                        }

                        // 更新baseField
                        baseField["m_Width"].AsInt = width;
                        baseField["m_Height"].AsInt = height;
                        baseField["m_MipCount"].AsInt = mips;
                        baseField["m_CompleteImageSize"].AsInt = encodedData.Length;
                        baseField["m_TextureFormat"].AsInt = (int)format;

                        // 检查是否有StreamData(外部resS文件)
                        AssetTypeValueField streamData = baseField["m_StreamData"];
                        string streamPath = streamData["path"].AsString;
                        
                        if (!string.IsNullOrEmpty(streamPath))
                        {
                            // 使用resS外部文件存储纹理数据
                            string resSName = Path.GetFileName(streamPath.Replace("archive:/", ""));
                            
                            if (!resSDataMap.ContainsKey(resSName))
                            {
                                resSDataMap[resSName] = new List<(long offset, byte[] data)>();
                            }
                            
                            // 暂时保存数据,稍后写入resS
                            long currentOffset = 0;
                            if (resSDataMap[resSName].Count > 0)
                            {
                                var lastEntry = resSDataMap[resSName][resSDataMap[resSName].Count - 1];
                                currentOffset = lastEntry.offset + lastEntry.data.Length;
                            }
                            
                            resSDataMap[resSName].Add((currentOffset, encodedData));
                            
                            // 更新StreamData引用
                            streamData["offset"].AsUInt = (uint)currentOffset;
                            streamData["size"].AsUInt = (uint)encodedData.Length;
                            // 保持path不变
                            
                            // 清空内嵌图像数据
                            AssetTypeValueField imageData = baseField["image data"];
                            imageData.Value.ValueType = AssetValueType.ByteArray;
                            imageData.TemplateField.ValueType = AssetValueType.ByteArray;
                            imageData.AsByteArray = new byte[0];
                        }
                        else
                        {
                            // 无StreamData,内嵌到CAB文件
                            streamData["offset"].AsInt = 0;
                            streamData["size"].AsInt = 0;
                            streamData["path"].AsString = "";
                            
                            AssetTypeValueField imageData = baseField["image data"];
                            imageData.Value.ValueType = AssetValueType.ByteArray;
                            imageData.TemplateField.ValueType = AssetValueType.ByteArray;
                            imageData.AsByteArray = encodedData;
                        }

                        // 创建replacer
                        byte[] newAssetData = baseField.WriteToByteArray();
                        var replacer = new AssetsReplacerFromMemory(
                            textureInfo.PathId, 
                            textureInfo.TypeId, 
                            0xFFFF, 
                            newAssetData
                        );
                        assetsReplacers.Add(replacer);
                        fileModified = true;
                        modifiedCount++;

                        Console.WriteLine($"    ✓ 纹理已更新: {width}x{height}");
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"    ✗ 处理失败: {ex.Message}");
                    }
                }

                // 如果指定了新的资产名称，还需要更新 Sprite 和 AssetBundle 资产
                if (!string.IsNullOrEmpty(newAssetName))
                {
                    // 更新 Sprite 资产名称
                    var spriteInfos = assetsFileInst.file.GetAssetsOfType(AssetClassID.Sprite);
                    foreach (AssetFileInfo spriteInfo in spriteInfos)
                    {
                        try
                        {
                            AssetTypeValueField spriteField = am.GetBaseField(assetsFileInst, spriteInfo);
                            if (spriteField != null)
                            {
                                string oldSpriteName = spriteField["m_Name"].AsString;
                                spriteField["m_Name"].AsString = newAssetName;
                                
                                byte[] spriteData = spriteField.WriteToByteArray();
                                var spriteReplacer = new AssetsReplacerFromMemory(
                                    spriteInfo.PathId,
                                    spriteInfo.TypeId,
                                    0xFFFF,
                                    spriteData
                                );
                                assetsReplacers.Add(spriteReplacer);
                                fileModified = true;
                                Console.WriteLine($"    更新Sprite名称: {oldSpriteName} -> {newAssetName}");
                            }
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"    ✗ 更新Sprite失败: {ex.Message}");
                        }
                    }

                    // 更新 AssetBundle 资产名称（内部路径）
                    var assetBundleInfos = assetsFileInst.file.GetAssetsOfType(AssetClassID.AssetBundle);
                    foreach (AssetFileInfo bundleInfo in assetBundleInfos)
                    {
                        try
                        {
                            AssetTypeValueField bundleField = am.GetBaseField(assetsFileInst, bundleInfo);
                            if (bundleField != null)
                            {
                                string oldBundleName = bundleField["m_Name"].AsString;
                                string oldAssetBundleName = bundleField["m_AssetBundleName"].AsString;
                                
                                // 构建新的内部路径
                                string newBundlePath = Path.GetFileName(outputBundlePath);
                                string newBundleFileName = Path.GetFileNameWithoutExtension(newBundlePath);
                                
                                // 检测是否为 _s 版本
                                bool isSmallVersion = newBundleFileName.EndsWith("_s");
                                string folderName = isSmallVersion ? "jacket_s" : "jacket";
                                
                                string newBundleName = $"{folderName}/{newBundlePath}";
                                bundleField["m_Name"].AsString = newBundleName;
                                bundleField["m_AssetBundleName"].AsString = newBundleName;
                                
                                // 更新 m_Container 中的资产路径
                                AssetTypeValueField containerField = bundleField["m_Container"]["Array"];
                                if (containerField != null && containerField.Children != null)
                                {
                                    foreach (var containerItem in containerField.Children)
                                    {
                                        var firstField = containerItem["first"];
                                        if (firstField != null && !firstField.IsDummy)
                                        {
                                            string oldPath = firstField.AsString;
                                            string newPath = oldPath;
                                            
                                            // 使用正则表达式替换路径中的文件名
                                            // 例如: assets/assetbundle/jacket/ui_jacket_000017.png -> assets/assetbundle/jacket/ui_jacket_000999.png
                                            // 或: assets/assetbundle/jacket_s/ui_jacket_000017_s.png -> assets/assetbundle/jacket_s/ui_jacket_000999_s.png
                                            if (oldPath.Contains("ui_jacket_"))
                                            {
                                                // 替换文件夹名称 (jacket 或 jacket_s)
                                                if (isSmallVersion)
                                                {
                                                    newPath = newPath.Replace("/jacket/", "/jacket_s/");
                                                }
                                                else
                                                {
                                                    newPath = newPath.Replace("/jacket_s/", "/jacket/");
                                                }
                                                
                                                // 替换文件名中的 ID (保持 _s 后缀)
                                                newPath = System.Text.RegularExpressions.Regex.Replace(
                                                    newPath,
                                                    @"ui_jacket_\d+(_s)?",
                                                    newBundleFileName
                                                );
                                                
                                                firstField.AsString = newPath;
                                                Console.WriteLine($"    更新Container路径: {oldPath} -> {newPath}");
                                            }
                                        }
                                    }
                                }
                                
                                byte[] bundleData = bundleField.WriteToByteArray();
                                var bundleReplacer = new AssetsReplacerFromMemory(
                                    bundleInfo.PathId,
                                    bundleInfo.TypeId,
                                    0xFFFF,
                                    bundleData
                                );
                                assetsReplacers.Add(bundleReplacer);
                                fileModified = true;
                                Console.WriteLine($"    更新AssetBundle名称: {oldBundleName} -> {newBundleName}");
                                Console.WriteLine($"    更新AssetBundleName: {oldAssetBundleName} -> {newBundleName}");
                            }
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"    ✗ 更新AssetBundle失败: {ex.Message}");
                        }
                    }
                }

                // 如果文件被修改，写入新的assets数据
                if (fileModified)
                {
                    using MemoryStream newAssetStream = new MemoryStream();
                    using AssetsFileWriter writer = new AssetsFileWriter(newAssetStream);
                    
                    assetsFileInst.file.Write(writer, 0, assetsReplacers);
                    
                    byte[] newAssetData = newAssetStream.ToArray();
                    var bundleReplacer = new BundleReplacerFromMemory(
                        assetPath, 
                        assetPath, 
                        true, 
                        newAssetData, 
                        -1
                    );
                    replacers.Add(bundleReplacer);
                }

                am.UnloadAssetsFile(assetsFileInst.path);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"  处理失败: {ex.Message}");
            }
        }

        // 写入resS文件
        if (resSDataMap.Count > 0)
        {
            Console.WriteLine($"\n正在更新resS文件...");
            foreach (var kvp in resSDataMap)
            {
                string resSName = kvp.Key;
                var dataList = kvp.Value;
                
                // 计算总大小
                long totalSize = 0;
                foreach (var entry in dataList)
                {
                    totalSize += entry.data.Length;
                }
                
                // 创建resS数据
                byte[] resSData = new byte[totalSize];
                foreach (var entry in dataList)
                {
                    Array.Copy(entry.data, 0, resSData, entry.offset, entry.data.Length);
                }
                
                // 创建resS replacer
                var resSReplacer = new BundleReplacerFromMemory(
                    resSName,
                    resSName,
                    true,
                    resSData,
                    -1
                );
                replacers.Add(resSReplacer);
                
                Console.WriteLine($"  ✓ {resSName}: {totalSize / 1024.0:F2} KB");
            }
        }

        // 写入新的Bundle文件
        Console.WriteLine($"\n正在写入新Bundle: {outputBundlePath}");
        using (FileStream fs = File.Open(outputBundlePath, FileMode.Create))
        using (AssetsFileWriter writer = new AssetsFileWriter(fs))
        {
            bundleFile.Write(writer, replacers);
        }

        am.UnloadAll();

        Console.WriteLine($"\n导入完成! 修改了 {modifiedCount} 个纹理");
    }

    /// <summary>
    /// 编码图像为Unity纹理格式
    /// </summary>
    private static byte[] EncodeTexture(Image<Rgba32> image, TextureFormat format, ref int mips)
    {
        try
        {
            int width = image.Width;
            int height = image.Height;

            // 检查是否可以生成mipmaps
            if (mips > 1 && (width != height || !IsPowerOfTwo(width)))
            {
                mips = 1;
            }

            return EncodeTextureData(image, width, height, format, mips);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// 获取resS纹理数据
    /// </summary>
    private static bool GetResSTexture(TextureFile texFile, AssetsFileInstance fileInst, AssetBundleFile bundle)
    {
        TextureFile.StreamingInfo streamInfo = texFile.m_StreamData;
        if (streamInfo.path != null && streamInfo.path != "")
        {
            string searchPath = streamInfo.path;
            if (searchPath.StartsWith("archive:/"))
                searchPath = searchPath.Substring(9);

            searchPath = Path.GetFileName(searchPath);

            AssetsFileReader reader = bundle.DataReader;
            AssetBundleDirectoryInfo[] dirInf = bundle.BlockAndDirInfo.DirectoryInfos;
            
            for (int i = 0; i < dirInf.Length; i++)
            {
                AssetBundleDirectoryInfo info = dirInf[i];
                if (info.Name == searchPath)
                {
                    reader.Position = info.Offset + (long)streamInfo.offset;
                    texFile.pictureData = reader.ReadBytes((int)streamInfo.size);
                    texFile.m_StreamData.offset = 0;
                    texFile.m_StreamData.size = 0;
                    texFile.m_StreamData.path = "";
                    return true;
                }
            }
            return false;
        }
        return true;
    }

    /// <summary>
    /// 获取原始纹理字节数据
    /// </summary>
    private static byte[] GetRawTextureBytes(TextureFile texFile, AssetsFileInstance inst)
    {
        return texFile.pictureData;
    }

    /// <summary>
    /// 清理文件名中的非法字符
    /// </summary>
    private static string SanitizeFileName(string fileName)
    {
        foreach (char c in Path.GetInvalidFileNameChars())
        {
            fileName = fileName.Replace(c, '_');
        }
        return fileName;
    }

    /// <summary>
    /// 检查是否为2的幂
    /// </summary>
    private static bool IsPowerOfTwo(int x)
    {
        return (x & (x - 1)) == 0 && x != 0;
    }

    /// <summary>
    /// 解码纹理数据为RGBA32
    /// </summary>
    private static byte[]? DecodeTexture(byte[] data, int width, int height, TextureFormat format)
    {
        try
        {
            // 尝试使用 AssetsTools.NET.Texture 的 DecodeManaged 方法解码所有格式
            byte[] decoded = TextureFile.DecodeManaged(data, format, width, height);
            
            // RGB转BGR (AssetRipper返回BGR格式,需要转换为RGB)
            for (int i = 0; i < decoded.Length; i += 4)
            {
                byte temp = decoded[i];
                decoded[i] = decoded[i + 2];
                decoded[i + 2] = temp;
            }
            
            return decoded;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"       解码错误: {ex.Message}");
            return null;
        }
    }



    /// <summary>
    /// 编码RGBA32数据为指定纹理格式
    /// 支持BC7、DXT1、DXT5等压缩格式
    /// </summary>
    private static byte[]? EncodeTextureData(Image<Rgba32> image, int width, int height, TextureFormat format, int mips)
    {
        try
        {
            // 获取RGBA32数据
            byte[] rgbaData = new byte[width * height * 4];
            image.CopyPixelDataTo(rgbaData);

            // 使用TextureEncoder编码为目标格式(支持BC7)
            byte[]? encodedData = TextureEncoder.Encode(rgbaData, width, height, format, quality: 5);
            
            if (encodedData == null)
            {
                Console.WriteLine($"       编码失败,回退到RGBA32");
                return rgbaData;
            }
            
            return encodedData;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"       编码错误: {ex.Message}");
            return null;
        }
    }
}
