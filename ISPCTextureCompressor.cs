using System.Runtime.InteropServices;

namespace AssetBundleCLI;

/// <summary>
/// ISPC纹理压缩器的P/Invoke绑定
/// 使用Intel ISPC Texture Compressor库
/// </summary>
public static class ISPCTextureCompressor
{
    private const string DllName = "ispc_texcomp";

    [StructLayout(LayoutKind.Sequential)]
    public struct rgba_surface
    {
        public IntPtr ptr;
        public int width;
        public int height;
        public int stride; // in bytes
    }

    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct bc7_enc_settings
    {
        public fixed byte mode_selection[4]; // bool array
        public fixed int refineIterations[8];

        public bool skip_mode2;
        public int fastSkipTreshold_mode1;
        public int fastSkipTreshold_mode3;
        public int fastSkipTreshold_mode7;

        public int mode45_channel0;
        public int refineIterations_channel;

        public int channels;
    }

    // BC7 compression profiles
    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern void GetProfile_ultrafast(ref bc7_enc_settings settings);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern void GetProfile_veryfast(ref bc7_enc_settings settings);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern void GetProfile_fast(ref bc7_enc_settings settings);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern void GetProfile_basic(ref bc7_enc_settings settings);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern void GetProfile_slow(ref bc7_enc_settings settings);

    // BC7 compression with alpha profiles
    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern void GetProfile_alpha_ultrafast(ref bc7_enc_settings settings);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern void GetProfile_alpha_veryfast(ref bc7_enc_settings settings);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern void GetProfile_alpha_fast(ref bc7_enc_settings settings);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern void GetProfile_alpha_basic(ref bc7_enc_settings settings);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern void GetProfile_alpha_slow(ref bc7_enc_settings settings);

    // BC7 compression
    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern void CompressBlocksBC7(ref rgba_surface src, IntPtr dst, ref bc7_enc_settings settings);

    // BC1 (DXT1) compression
    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern void CompressBlocksBC1(ref rgba_surface src, IntPtr dst);

    // BC3 (DXT5) compression
    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern void CompressBlocksBC3(ref rgba_surface src, IntPtr dst);

    /// <summary>
    /// 使用ISPC压缩BC7纹理
    /// </summary>
    public static byte[]? EncodeBC7(byte[] rgbaData, int width, int height, int quality = 3)
    {
        try
        {
            // 创建surface
            rgba_surface surface = new rgba_surface
            {
                width = width,
                height = height,
                stride = width * 4 // RGBA = 4 bytes per pixel
            };

            // 分配非托管内存
            IntPtr srcPtr = Marshal.AllocHGlobal(rgbaData.Length);
            Marshal.Copy(rgbaData, 0, srcPtr, rgbaData.Length);
            surface.ptr = srcPtr;

            // BC7每个4x4块占16字节
            int blockCountX = (width + 3) / 4;
            int blockCountY = (height + 3) / 4;
            int outputSize = blockCountX * blockCountY * 16;

            IntPtr dstPtr = Marshal.AllocHGlobal(outputSize);

            try
            {
                // 获取编码设置
                bc7_enc_settings settings = new bc7_enc_settings();

                // 根据质量选择profile
                switch (quality)
                {
                    case 0:
                    case 1:
                        GetProfile_alpha_ultrafast(ref settings);
                        break;
                    case 2:
                        GetProfile_alpha_veryfast(ref settings);
                        break;
                    case 3:
                        GetProfile_alpha_fast(ref settings);
                        break;
                    case 4:
                        GetProfile_alpha_basic(ref settings);
                        break;
                    default:
                        GetProfile_alpha_slow(ref settings);
                        break;
                }

                // 压缩
                CompressBlocksBC7(ref surface, dstPtr, ref settings);

                // 复制结果
                byte[] result = new byte[outputSize];
                Marshal.Copy(dstPtr, result, 0, outputSize);

                return result;
            }
            finally
            {
                Marshal.FreeHGlobal(srcPtr);
                Marshal.FreeHGlobal(dstPtr);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"       ISPC BC7编码失败: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// 使用ISPC压缩DXT1纹理
    /// </summary>
    public static byte[]? EncodeDXT1(byte[] rgbaData, int width, int height)
    {
        try
        {
            rgba_surface surface = new rgba_surface
            {
                width = width,
                height = height,
                stride = width * 4
            };

            IntPtr srcPtr = Marshal.AllocHGlobal(rgbaData.Length);
            Marshal.Copy(rgbaData, 0, srcPtr, rgbaData.Length);
            surface.ptr = srcPtr;

            // BC1每个4x4块占8字节
            int blockCountX = (width + 3) / 4;
            int blockCountY = (height + 3) / 4;
            int outputSize = blockCountX * blockCountY * 8;

            IntPtr dstPtr = Marshal.AllocHGlobal(outputSize);

            try
            {
                CompressBlocksBC1(ref surface, dstPtr);

                byte[] result = new byte[outputSize];
                Marshal.Copy(dstPtr, result, 0, outputSize);

                return result;
            }
            finally
            {
                Marshal.FreeHGlobal(srcPtr);
                Marshal.FreeHGlobal(dstPtr);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"       ISPC DXT1编码失败: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// 使用ISPC压缩DXT5纹理
    /// </summary>
    public static byte[]? EncodeDXT5(byte[] rgbaData, int width, int height)
    {
        try
        {
            rgba_surface surface = new rgba_surface
            {
                width = width,
                height = height,
                stride = width * 4
            };

            IntPtr srcPtr = Marshal.AllocHGlobal(rgbaData.Length);
            Marshal.Copy(rgbaData, 0, srcPtr, rgbaData.Length);
            surface.ptr = srcPtr;

            // BC3每个4x4块占16字节
            int blockCountX = (width + 3) / 4;
            int blockCountY = (height + 3) / 4;
            int outputSize = blockCountX * blockCountY * 16;

            IntPtr dstPtr = Marshal.AllocHGlobal(outputSize);

            try
            {
                CompressBlocksBC3(ref surface, dstPtr);

                byte[] result = new byte[outputSize];
                Marshal.Copy(dstPtr, result, 0, outputSize);

                return result;
            }
            finally
            {
                Marshal.FreeHGlobal(srcPtr);
                Marshal.FreeHGlobal(dstPtr);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"       ISPC DXT5编码失败: {ex.Message}");
            return null;
        }
    }
}
