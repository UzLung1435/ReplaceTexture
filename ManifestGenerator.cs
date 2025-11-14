using System.Security.Cryptography;
using System.Text;
using AssetsTools.NET;
using AssetsTools.NET.Extra;

namespace AssetBundleCLI
{
    /// <summary>
    /// 用于生成Unity AssetBundle的.manifest文件
    /// </summary>
    public class ManifestGenerator
    {
        /// <summary>
        /// 为指定的AssetBundle生成.manifest文件
        /// </summary>
        /// <param name="bundlePath">AssetBundle文件路径</param>
        /// <param name="outputPath">输出的.manifest文件路径,如果为null则使用bundlePath+".manifest"</param>
        /// <returns>是否成功生成</returns>
        public static bool GenerateManifest(string bundlePath, string? outputPath = null)
        {
            try
            {
                if (outputPath == null)
                {
                    outputPath = bundlePath + ".manifest";
                }

                Console.WriteLine($"正在为 {Path.GetFileName(bundlePath)} 生成manifest文件...");

                // 计算CRC32
                uint crc = CalculateCRC32(bundlePath);
                Console.WriteLine($"  CRC32: {crc}");

                // 计算文件哈希
                string assetFileHash = CalculateMD5(bundlePath);
                Console.WriteLine($"  AssetFileHash: {assetFileHash}");

                // 加载Bundle获取资产信息
                var manager = new AssetsManager();
                manager.LoadClassPackage("Libs/classdata.tpk");
                
                var bundleInst = manager.LoadBundleFile(bundlePath, false);
                var assetFiles = bundleInst.file.GetAllFileNames();
                
                List<int> classTypes = new List<int>();
                List<string> assetPaths = new List<string>();
                string typeTreeHash = "";

                // 遍历所有资产文件
                foreach (var assetFileName in assetFiles)
                {
                    if (assetFileName.EndsWith(".resS") || assetFileName.EndsWith(".resource"))
                        continue;

                    var assetInst = manager.LoadAssetsFileFromBundle(bundleInst, assetFileName, false);
                    var assetsFile = assetInst.file;

                    // 收集类型信息
                    foreach (var info in assetsFile.AssetInfos)
                    {
                        int classId = info.TypeId;
                        // 跳过 AssetBundle 类型 (142)，因为它是容器本身而不是资产
                        if (classId != 142 && !classTypes.Contains(classId))
                        {
                            classTypes.Add(classId);
                        }
                    }

                    // 收集资产路径
                    foreach (var info in assetsFile.AssetInfos)
                    {
                        var baseField = manager.GetBaseField(assetInst, info);
                        if (baseField != null)
                        {
                            // 尝试获取m_Name字段
                            var nameField = baseField["m_Name"];
                            if (nameField != null && !nameField.IsDummy)
                            {
                                string assetName = nameField.AsString;
                                if (!string.IsNullOrEmpty(assetName))
                                {
                                    // 构造资产路径 (简化版本,实际Unity会存储完整路径)
                                    string assetPath = $"Assets/AssetBundle/{assetName}";
                                    if (!assetPaths.Contains(assetPath))
                                    {
                                        assetPaths.Add(assetPath);
                                    }
                                }
                            }
                        }
                    }

                    // 计算TypeTree哈希 (简化版本,使用文件信息生成)
                    typeTreeHash = CalculateTypeTreeHash(assetsFile);
                }

                classTypes.Sort();

                // 生成manifest内容
                var sb = new StringBuilder();
                sb.AppendLine("ManifestFileVersion: 0");
                sb.AppendLine($"CRC: {crc}");
                sb.AppendLine("Hashes:");
                sb.AppendLine("  AssetFileHash:");
                sb.AppendLine("    serializedVersion: 2");
                sb.AppendLine($"    Hash: {assetFileHash}");
                sb.AppendLine("  TypeTreeHash:");
                sb.AppendLine("    serializedVersion: 2");
                sb.AppendLine($"    Hash: {typeTreeHash}");
                sb.AppendLine("HashAppended: 0");
                sb.AppendLine("ClassTypes:");
                
                foreach (var classId in classTypes)
                {
                    sb.AppendLine($"- Class: {classId}");
                    sb.AppendLine("  Script: {instanceID: 0}");
                }

                sb.AppendLine("Assets:");
                if (assetPaths.Count > 0)
                {
                    foreach (var path in assetPaths)
                    {
                        sb.AppendLine($"- {path}");
                    }
                }
                else
                {
                    // 如果没有找到资产路径,使用默认值
                    sb.AppendLine($"- Assets/AssetBundle/{Path.GetFileNameWithoutExtension(bundlePath)}");
                }

                sb.AppendLine("Dependencies: []");

                // 写入文件
                File.WriteAllText(outputPath, sb.ToString());
                Console.WriteLine($"✓ Manifest已生成: {outputPath}");

                manager.UnloadAll();
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"生成manifest失败: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// 计算文件的CRC32校验和
        /// </summary>
        private static uint CalculateCRC32(string filePath)
        {
            const uint polynomial = 0xEDB88320;
            uint[] table = new uint[256];

            // 构建CRC32查找表
            for (uint i = 0; i < 256; i++)
            {
                uint crc = i;
                for (int j = 0; j < 8; j++)
                {
                    if ((crc & 1) != 0)
                        crc = (crc >> 1) ^ polynomial;
                    else
                        crc >>= 1;
                }
                table[i] = crc;
            }

            // 计算文件CRC32
            uint hash = 0xFFFFFFFF;
            using (var fs = File.OpenRead(filePath))
            {
                int b;
                while ((b = fs.ReadByte()) != -1)
                {
                    hash = (hash >> 8) ^ table[(hash ^ b) & 0xFF];
                }
            }

            return ~hash;
        }

        /// <summary>
        /// 计算文件的MD5哈希
        /// </summary>
        private static string CalculateMD5(string filePath)
        {
            using (var md5 = MD5.Create())
            using (var stream = File.OpenRead(filePath))
            {
                var hash = md5.ComputeHash(stream);
                return BitConverter.ToString(hash).Replace("-", "").ToLower();
            }
        }

        /// <summary>
        /// 计算TypeTree哈希 (简化版本)
        /// </summary>
        private static string CalculateTypeTreeHash(AssetsFile assetsFile)
        {
            // 使用文件的metadata生成一个哈希
            using (var md5 = MD5.Create())
            {
                var data = new List<byte>();
                
                // 添加版本信息
                string versionStr = assetsFile.Metadata.UnityVersion;
                data.AddRange(Encoding.UTF8.GetBytes(versionStr));
                
                // 添加类型信息
                foreach (var typeInfo in assetsFile.Metadata.TypeTreeTypes)
                {
                    data.AddRange(BitConverter.GetBytes(typeInfo.TypeId));
                }

                var hash = md5.ComputeHash(data.ToArray());
                return BitConverter.ToString(hash).Replace("-", "").ToLower();
            }
        }
    }
}
