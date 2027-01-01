using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SevenDawns.EditorTools
{
    /// <summary>
    /// Imports everything under Assets/Art as sprites and keeps the game's picture list up to date.
    /// Settings are applied the first time a file is seen, so later changes in the Inspector are kept.
    /// </summary>
    public class ArtImport : AssetPostprocessor
    {
        const string Root = "Assets/Art/", Kit = Root + "UI Pack/", LibraryPath = "Assets/Game/Resources/ArtLibrary.asset";

        static bool IsPicture(string path) => path.StartsWith(Root) && path.EndsWith(".png");

        // Raise this to have every picture imported again after changing what this class does to them.
        public override uint GetVersion() => 1;

        void OnPreprocessTexture()
        {
            var importer = (TextureImporter)assetImporter;
            if (!IsPicture(assetPath) || !importer.importSettingsMissing) return;

            var name = Path.GetFileNameWithoutExtension(assetPath);
            var wholeScreen = name.StartsWith("BG_") || name.StartsWith("END_");
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = !wholeScreen;
            importer.wrapMode = TextureWrapMode.Clamp;
            // Small pictures are often drawn much smaller than they are stored. Sizes that are not powers of two
            // (the characters) get no mipmaps: with them they could not be compressed.
            importer.GetSourceTextureWidthAndHeight(out var width, out var height);
            importer.mipmapEnabled = !wholeScreen && Mathf.IsPowerOfTwo(width) && Mathf.IsPowerOfTwo(height);
            importer.maxTextureSize = 2048;
            importer.spriteBorder = Border(name);
            foreach (var phone in new[] { "Android", "iPhone" })
                importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
                    { name = phone, overridden = true, maxTextureSize = 2048, format = TextureImporterFormat.ASTC_6x6 });

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
        }

        // Corners that must keep their shape when a piece is stretched: left, bottom, right, top.
        static Vector4 Border(string name)
        {
            if (name == "MATCH_BOARD_FRAME") return Vector4.one * 190f;
            if (name == "BARRICADE_DOOR_DROP_ZONE" || name.StartsWith("PLAN_") && name.EndsWith("_ZONE")) return Vector4.zero;
            if (!name.StartsWith("button_") || name.Contains("_round_")) return Vector4.zero;
            return name.Contains("_depth_") ? new Vector4(20f, 28f, 20f, 20f) : Vector4.one * 20f;
        }

        /// <summary>
        /// The kit's icons are black and its buttons blue. Both are turned to white and grey as they are
        /// imported, so the game can give them any colour. The files themselves are not changed.
        /// </summary>
        void OnPostprocessTexture(Texture2D texture)
        {
            var icon = assetPath.StartsWith(Kit + "Game Icons/");
            var button = assetPath.StartsWith(Kit + "UI Blue/button_");
            if (!icon && !button) return;

            for (var level = 0; level < texture.mipmapCount; level++)
            {
                var pixels = texture.GetPixels32(level);
                byte brightest = 1;
                foreach (var p in pixels)
                    if (p.a > 200) brightest = (byte)Mathf.Max(brightest, p.r, p.g, p.b);
                for (var i = 0; i < pixels.Length; i++)
                {
                    var p = pixels[i];
                    var grey = icon ? (byte)255 : (byte)Mathf.Min(255, Mathf.Max(p.r, p.g, p.b) * 255 / brightest);
                    pixels[i] = new Color32(grey, grey, grey, p.a);
                }
                texture.SetPixels32(pixels, level);
            }
        }

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (imported.Concat(deleted).Concat(moved).Concat(movedFrom).Any(IsPicture))
                EditorApplication.delayCall += RefreshLibrary;
        }

        [MenuItem("Seven Dawns/Refresh Art")]
        public static void RefreshLibrary()
        {
            var found = new SortedDictionary<string, Sprite>(System.StringComparer.Ordinal);
            foreach (var guid in AssetDatabase.FindAssets("t:Sprite", new[] { Root.TrimEnd('/') }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var id = path.StartsWith(Kit)
                    ? path.Substring(Kit.Length, path.Length - Kit.Length - Path.GetExtension(path).Length)
                    : Path.GetFileNameWithoutExtension(path);
                if (path.StartsWith(Kit) && !ArtLibrary.UiPieces.Contains(id)) continue;
                if (found.ContainsKey(id)) Debug.LogWarning("Two pictures are named " + id + ". Using one, ignoring " + path);
                else found[id] = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            }

            var library = AssetDatabase.LoadAssetAtPath<ArtLibrary>(LibraryPath);
            var isNew = library == null;
            if (isNew) library = ScriptableObject.CreateInstance<ArtLibrary>();
            else if (library.ids.SequenceEqual(found.Keys) && library.sprites.SequenceEqual(found.Values)) return;

            library.ids = found.Keys.ToList();
            library.sprites = found.Values.ToList();
            if (isNew) AssetDatabase.CreateAsset(library, LibraryPath);
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssetIfDirty(library);
        }
    }
}
