using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace MonsterKitchen.EditorTools
{
    /// <summary>
    /// 프로젝트 공통 설정(플레이어 설정, TextMeshPro 한글 폰트)을 한 번에 적용한다.
    /// 메뉴: Tools > Monster Kitchen > Apply Project Settings
    /// 배치 모드: -executeMethod MonsterKitchen.EditorTools.ProjectSetup.ApplyFromCommandLine
    /// </summary>
    public static class ProjectSetup
    {
        const string FontFolder = "Assets/_Project/Art/Fonts";
        const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";

        public static readonly string BoldFontAssetPath = FontFolder + "/Paperlogy-Bold SDF.asset";
        public static readonly string MediumFontAssetPath = FontFolder + "/Paperlogy-Medium SDF.asset";

        [MenuItem("Tools/Monster Kitchen/Apply Project Settings")]
        public static void Apply()
        {
            ApplyPlayerSettings();
            if (!ImportTmpEssentialsIfMissing())
            {
                // TMP 리소스는 임포트가 끝난 뒤에 폰트 에셋을 만들 수 있으므로 다음 호출에서 이어서 진행한다.
                Debug.Log("[ProjectSetup] TMP Essential Resources imported. Run Apply again to create font assets.");
                return;
            }
            CreateFontAssets();
            AssetDatabase.SaveAssets();
            Debug.Log("[ProjectSetup] Project settings applied.");
        }

        /// <summary>
        /// 배치 모드에서는 패키지 임포트가 비동기로 끝나므로 -quit 없이 실행하고, 완료 후 직접 종료한다.
        /// </summary>
        public static void ApplyFromCommandLine()
        {
            if (File.Exists(TmpSettingsPath))
            {
                Apply();
                EditorApplication.Exit(0);
                return;
            }

            AssetDatabase.importPackageCompleted += _ =>
            {
                AssetDatabase.Refresh();
                Apply();
                EditorApplication.Exit(0);
            };
            AssetDatabase.importPackageFailed += (_, error) =>
            {
                Debug.LogError("[ProjectSetup] TMP import failed: " + error);
                EditorApplication.Exit(1);
            };
            ImportTmpEssentialsIfMissing();
        }

        static void ApplyPlayerSettings()
        {
            PlayerSettings.companyName = "MetabusTeam";
            PlayerSettings.productName = "Monster Kitchen Defense";

            // 두 플레이어 창을 한 PC에서 띄워 테스트할 수 있도록 백그라운드에서도 계속 실행한다.
            PlayerSettings.runInBackground = true;
            PlayerSettings.visibleInBackground = true;

            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.forceSingleInstance = false;

            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/Sprites/UI/app_icon.png");
            if (icon != null)
                PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
        }

        /// <returns>이미 임포트되어 있으면 true</returns>
        static bool ImportTmpEssentialsIfMissing()
        {
            if (File.Exists(TmpSettingsPath))
                return true;

            var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.unity.ugui");
            string unityPackage = Path.Combine(package.resolvedPath, "Package Resources", "TMP Essential Resources.unitypackage");
            UnityEditor.AssetPackage.Package.Import(unityPackage, false);
            AssetDatabase.Refresh();
            return false;
        }

        static void CreateFontAssets()
        {
            var bold = CreateFontAsset(FontFolder + "/Paperlogy-Bold.ttf", BoldFontAssetPath);
            var medium = CreateFontAsset(FontFolder + "/Paperlogy-Medium.ttf", MediumFontAssetPath);

            var settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>(TmpSettingsPath);
            var so = new SerializedObject(settings);
            so.FindProperty("m_defaultFontAsset").objectReferenceValue = bold;
            var fallbacks = so.FindProperty("m_fallbackFontAssets");
            fallbacks.ClearArray();
            fallbacks.InsertArrayElementAtIndex(0);
            fallbacks.GetArrayElementAtIndex(0).objectReferenceValue = medium;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);
        }

        static TMP_FontAsset CreateFontAsset(string fontPath, string assetPath)
        {
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            if (existing != null)
                return existing;

            var font = AssetDatabase.LoadAssetAtPath<Font>(fontPath);
            // 한글은 글자 수가 많으므로 필요한 글자만 실행 중에 아틀라스에 추가하는 Dynamic 방식을 쓴다.
            var fontAsset = TMP_FontAsset.CreateFontAsset(font, 72, 8, GlyphRenderMode.SDFAA, 2048, 2048,
                AtlasPopulationMode.Dynamic, true);
            fontAsset.name = Path.GetFileNameWithoutExtension(assetPath);
            AssetDatabase.CreateAsset(fontAsset, assetPath);

            fontAsset.atlasTextures[0].name = fontAsset.name + " Atlas";
            AssetDatabase.AddObjectToAsset(fontAsset.atlasTextures[0], fontAsset);
            fontAsset.material.name = fontAsset.name + " Material";
            AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);

            // 자주 쓰는 글자는 미리 넣어 두어 첫 표시 때 끊김을 줄인다.
            fontAsset.TryAddCharacters(CommonCharacters, out _);
            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssets();
            return fontAsset;
        }

        const string CommonCharacters =
            " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~×·→" +
            "몬스터키친디펜스요리소환방어맵주방포털식당체력웨이브정비시간다음속성불물풀음식재고동료러시경보보스등장" +
            "고기생선채소손질조리화로냄비접시작업대납품쓰레기통매운꼬치해물수프새싹샐러드탄실패" +
            "불꼬몽화산몽물방몽해일몽새싹몽덩굴몽먹보몽일반형돌격형탱커형대식가킹" +
            "게임시작하기종료방만들기참가코드입력준비완료중로비돌아가기다시설정마이크음량상대음소거항상켜기" +
            "클리어오버도달처치한적수플레이남은기록명마리분초개진화상점선택들고있는것주문서채팅보내기연결" +
            "호스트클라이언트접속실패성공대기취소확인닫기이동하는";
    }
}
