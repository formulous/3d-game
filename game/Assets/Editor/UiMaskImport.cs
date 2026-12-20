using UnityEditor;

namespace Game.EditorTools
{
    public sealed class UiMaskImport : AssetPostprocessor
    {
        const string BagName = "/Resources/UI/BagSilhouette.png";

        void OnPreprocessTexture()
        {
            if (!assetPath.EndsWith(BagName)) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.isReadable = true;
            importer.mipmapEnabled = false;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 2048;
        }
    }
}
