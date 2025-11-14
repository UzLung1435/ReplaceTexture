using System;
using AssetsTools.NET.Texture;

namespace AssetBundleCLI;

/// <summary>
/// 纹理编码器 - 支持BC7/DXT等压缩格式
/// 使用BCnEncoder.NET进行纹理压缩
/// </summary>
public class TextureEncoder
{
    /// <summary>
    /// 编码纹理数据到指定格式
    /// </summary>
    public static byte[]? Encode(byte[] rgbaData, int width, int height, TextureFormat format, int quality = 5)
    {
        // BC7使用BCnEncoder编码
        if (format == TextureFormat.BC7)
        {
            return EncodeBC7(rgbaData, width, height, quality);
        }
        
        // DXT1/DXT5也可以支持
        if (format == TextureFormat.DXT1)
        {
            return EncodeDXT1(rgbaData, width, height, quality);
        }
        
        if (format == TextureFormat.DXT5)
        {
            return EncodeDXT5(rgbaData, width, height, quality);
        }

        // 其他格式直接返回RGBA32
        return rgbaData;
    }

    /// <summary>
    /// 使用ISPC编码BC7格式 (Unity标准)
    /// </summary>
    private static byte[]? EncodeBC7(byte[] rgbaData, int width, int height, int quality)
    {
        byte[]? result = ISPCTextureCompressor.EncodeBC7(rgbaData, width, height, quality);
        
        if (result != null)
        {
            Console.WriteLine($"       BC7编码成功: {rgbaData.Length} -> {result.Length} 字节");
        }
        
        return result;
    }

    /// <summary>
    /// 使用ISPC编码DXT1格式 (Unity标准)
    /// </summary>
    private static byte[]? EncodeDXT1(byte[] rgbaData, int width, int height, int quality)
    {
        byte[]? result = ISPCTextureCompressor.EncodeDXT1(rgbaData, width, height);
        
        if (result != null)
        {
            Console.WriteLine($"       DXT1编码成功: {rgbaData.Length} -> {result.Length} 字节");
        }
        
        return result;
    }

    /// <summary>
    /// 使用ISPC编码DXT5格式 (Unity标准)
    /// </summary>
    private static byte[]? EncodeDXT5(byte[] rgbaData, int width, int height, int quality)
    {
        byte[]? result = ISPCTextureCompressor.EncodeDXT5(rgbaData, width, height);
        
        if (result != null)
        {
            Console.WriteLine($"       DXT5编码成功: {rgbaData.Length} -> {result.Length} 字节");
        }
        
        return result;
    }
}
