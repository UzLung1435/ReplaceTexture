using AssetsTools.NET;
using AssetsTools.NET.Extra;

namespace AssetBundleCLI;

public class DebugTexture
{
    public static void DumpTextureInfo(string bundlePath)
    {
        AssetsManager am = new AssetsManager();
        string classdataPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Libs", "classdata.tpk");
        am.LoadClassPackage(classdataPath);

        BundleFileInstance bundleInst = am.LoadBundleFile(bundlePath, true);
        
        foreach (var dirInfo in bundleInst.file.BlockAndDirInfo.DirectoryInfos)
        {
            if (dirInfo.Name.EndsWith(".resS")) continue;
            
            Console.WriteLine($"\n=== {dirInfo.Name} ===");
            var assetsInst = am.LoadAssetsFileFromBundle(bundleInst, dirInfo.Name, false);
            
            var textureInfos = assetsInst.file.GetAssetsOfType(AssetClassID.Texture2D);
            foreach (var textureInfo in textureInfos)
            {
                var baseField = am.GetBaseField(assetsInst, textureInfo);
                
                Console.WriteLine($"\n纹理: {baseField["m_Name"].AsString}");
                Console.WriteLine($"  Width: {baseField["m_Width"].AsInt}");
                Console.WriteLine($"  Height: {baseField["m_Height"].AsInt}");
                Console.WriteLine($"  Format: {baseField["m_TextureFormat"].AsInt}");
                Console.WriteLine($"  CompleteImageSize: {baseField["m_CompleteImageSize"].AsInt}");
                
                var streamData = baseField["m_StreamData"];
                Console.WriteLine($"  StreamData:");
                Console.WriteLine($"    offset: {streamData["offset"].AsUInt}");
                Console.WriteLine($"    size: {streamData["size"].AsUInt}");
                Console.WriteLine($"    path: {streamData["path"].AsString}");
                
                var imageData = baseField["image data"];
                Console.WriteLine($"  image data length: {imageData.AsByteArray?.Length ?? 0}");
            }
        }
        
        am.UnloadAll();
    }
}
