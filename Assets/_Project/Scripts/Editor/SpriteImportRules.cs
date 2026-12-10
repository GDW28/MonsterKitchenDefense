using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace MonsterKitchen.EditorTools
{
    /// <summary>
    /// Assets/_Project/Art/Sprites 아래 PNG를 폴더별 규칙에 맞춰 스프라이트로 가져온다.
    /// 새 그림을 같은 이름으로 덮어쓰면 같은 설정이 자동으로 적용된다.
    /// </summary>
    public class SpriteImportRules : AssetPostprocessor
    {
        public const string SpriteRoot = "Assets/_Project/Art/Sprites/";

        /// <summary>폴더별 1유닛당 픽셀 수</summary>
        static readonly Dictionary<string, float> PixelsPerUnit = new()
        {
            { "Characters", 100f },
            { "Monsters", 128f },
            { "Kitchen", 128f },
            { "Items", 128f },
            { "Map", 100f },
            { "FX", 128f },
            { "UI", 100f },
            { "Icons", 100f },
        };

        /// <summary>바닥에 닿는 지점을 기준점으로 쓰는 폴더(위아래 정렬이 발 위치 기준이 된다)</summary>
        static readonly Dictionary<string, Vector2> Pivots = new()
        {
            { "Characters", new Vector2(0.5f, 0.06f) },
            { "Monsters", new Vector2(0.5f, 0.1f) },
            { "Kitchen", new Vector2(0.5f, 0.12f) },
        };

        /// <summary>폴더 규칙과 다르게 기준점을 정할 스프라이트</summary>
        static readonly Dictionary<string, Vector2> NamePivots = new()
        {
            { "restaurant", new Vector2(0.5f, 0.06f) },
        };

        /// <summary>9-슬라이스 UI 스프라이트의 테두리(픽셀)</summary>
        static readonly Dictionary<string, Vector4> Borders = new()
        {
            { "ui_rounded", new Vector4(32, 32, 32, 32) },
            { "ui_rounded_small", new Vector4(14, 14, 14, 14) },
            { "ui_pill", new Vector4(47, 47, 47, 47) },
            { "ui_frame", new Vector4(32, 32, 32, 32) },
            { "ui_shadow", new Vector4(54, 54, 54, 54) },
        };

        /// <summary>바닥처럼 반복해서 까는 스프라이트</summary>
        static readonly HashSet<string> Tiled = new() { "tile_grass", "tile_floor" };

        /// <summary>규칙을 바꾸면 이 숫자를 올린다. 그러면 해당 스프라이트가 모두 다시 임포트된다.</summary>
        public override uint GetVersion() => 4;

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(SpriteRoot) || !assetPath.EndsWith(".png"))
                return;

            var importer = (TextureImporter)assetImporter;
            string folder = Path.GetFileName(Path.GetDirectoryName(assetPath));
            string name = Path.GetFileNameWithoutExtension(assetPath);

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.wrapMode = Tiled.Contains(name) ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.spritePixelsPerUnit = PixelsPerUnit.TryGetValue(folder, out float ppu) ? ppu : 100f;
            importer.maxTextureSize = 4096;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = Tiled.Contains(name) || Borders.ContainsKey(name) ? SpriteMeshType.FullRect : SpriteMeshType.Tight;
            if (NamePivots.TryGetValue(name, out var namedPivot))
            {
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spritePivot = namedPivot;
            }
            else if (Pivots.TryGetValue(folder, out var pivot) && !name.StartsWith("shadow"))
            {
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spritePivot = pivot;
            }
            else
            {
                settings.spriteAlignment = (int)SpriteAlignment.Center;
            }
            importer.SetTextureSettings(settings);

            if (Borders.TryGetValue(name, out var border))
                importer.spriteBorder = border;
        }
    }
}
