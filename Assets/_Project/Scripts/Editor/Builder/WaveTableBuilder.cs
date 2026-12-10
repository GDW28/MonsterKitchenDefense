using System.Collections.Generic;
using MonsterKitchen.Data;
using UnityEditor;

namespace MonsterKitchen.EditorTools
{
    /// <summary>
    /// 기획서 5.3 웨이브 구성표를 그대로 데이터로 만든다(이미 에셋이 있으면 건드리지 않는다).
    /// 1~4 일반(6~12) / 5 러시(30) / 6~9 일반(14~20, 탱커 첫 등장 6) / 10 러시(45) / 11~14 일반(22~28) /
    /// 15 러시(60) / 16~19 일반(30~36) / 20 보스(40 + 대식가 킹)
    /// </summary>
    public static class WaveTableBuilder
    {
        public const string Path = BuilderUtil.DataFolder + "/WaveTable.asset";

        const EnemyKind N = EnemyKind.Normal;
        const EnemyKind R = EnemyKind.Rusher;
        const EnemyKind T = EnemyKind.Tank;
        const Element F = Element.Fire;
        const Element W = Element.Water;
        const Element G = Element.Grass;

        public static WaveTable Build(bool reset)
        {
            bool exists = AssetDatabase.LoadAssetAtPath<WaveTable>(Path) != null;
            var table = BuilderUtil.LoadOrCreateAsset<WaveTable>(Path);
            if (exists && !reset && table.waves.Count > 0)
                return table;

            table.waves = new List<WaveDefinition>
            {
                // 1~4: 기본 조작 익히기(한 속성 위주라 예고를 보고 상성을 맞추기 쉽다)
                Wave(WaveType.Normal, Group(N, G, 6, 1.7f)),
                Wave(WaveType.Normal, Group(N, W, 8, 1.5f)),
                Wave(WaveType.Normal, Group(N, F, 6, 1.5f), Group(R, G, 4, 0.5f, 8f)),
                Wave(WaveType.Normal, Group(N, W, 6, 1.6f), Group(N, G, 6, 1.6f, 0.8f)),
                // 5: 첫 러시 — 일반형 21마리(배율 적용 시 약 28마리). 둘 다 요리하러 가도 버틸 수는 있게 한다.
                Wave(WaveType.Rush, Group(N, F, 7, 1.8f), Group(N, W, 7, 1.8f, 0.6f), Group(N, G, 7, 1.8f, 1.2f)),
                // 6~9: 돌격형/탱커형 등장
                Wave(WaveType.Normal, Group(N, F, 6, 1.5f), Group(T, W, 4, 3f, 3f), Group(R, G, 4, 0.5f, 10f)),
                Wave(WaveType.Normal, Group(N, G, 6, 1.4f), Group(N, W, 6, 1.4f, 0.7f), Group(R, F, 4, 0.5f, 11f)),
                Wave(WaveType.Normal, Group(N, W, 8, 1.3f), Group(T, F, 4, 3f, 2f), Group(R, W, 6, 0.5f, 12f)),
                Wave(WaveType.Normal, Group(N, F, 8, 1.3f), Group(T, G, 4, 3f, 2f), Group(R, F, 8, 0.45f, 12f)),
                // 10: 러시 — 전 종류 45마리
                Wave(WaveType.Rush, Group(N, F, 7, 2f), Group(N, W, 7, 2f, 0.7f), Group(N, G, 7, 2f, 1.4f),
                    Group(R, F, 5, 0.5f, 6f), Group(R, W, 5, 0.5f, 10f), Group(R, G, 5, 0.5f, 14f),
                    Group(T, F, 3, 4f, 3f), Group(T, W, 3, 4f, 4.3f), Group(T, G, 3, 4f, 5.6f)),
                // 11~14: 속성을 섞어서 등장
                Wave(WaveType.Normal, Group(N, G, 10, 1.2f), Group(R, W, 6, 0.5f, 8f), Group(T, F, 6, 2.6f, 2f)),
                Wave(WaveType.Normal, Group(N, F, 10, 1.2f), Group(R, G, 8, 0.45f, 8f), Group(T, W, 6, 2.6f, 2f)),
                Wave(WaveType.Normal, Group(N, W, 10, 1.2f), Group(R, F, 10, 0.45f, 7f), Group(T, G, 6, 2.6f, 2f)),
                Wave(WaveType.Normal, Group(N, F, 4, 1.8f), Group(N, W, 3, 1.8f, 0.6f), Group(N, G, 3, 1.8f, 1.2f),
                    Group(R, F, 4, 0.5f, 6f), Group(R, W, 3, 0.5f, 10f), Group(R, G, 3, 0.5f, 14f),
                    Group(T, F, 3, 3f, 2f), Group(T, W, 3, 3f, 3f), Group(T, G, 2, 3f, 4f)),
                // 15: 가장 어려운 러시 — 60마리
                Wave(WaveType.Rush, Group(N, F, 8, 1.9f), Group(N, W, 8, 1.9f, 0.6f), Group(N, G, 8, 1.9f, 1.2f),
                    Group(R, F, 8, 0.45f, 5f), Group(R, W, 8, 0.45f, 10f), Group(R, G, 8, 0.45f, 15f),
                    Group(T, F, 4, 3.8f, 2f), Group(T, W, 4, 3.8f, 3.2f), Group(T, G, 4, 3.8f, 4.4f)),
                // 16~19
                Wave(WaveType.Normal, Group(N, F, 12, 1.1f), Group(R, W, 10, 0.45f, 7f), Group(T, G, 8, 2.4f, 2f)),
                Wave(WaveType.Normal, Group(N, G, 12, 1.1f), Group(R, F, 12, 0.45f, 7f), Group(T, W, 8, 2.4f, 2f)),
                Wave(WaveType.Normal, Group(N, W, 12, 1.1f), Group(R, G, 12, 0.45f, 7f), Group(T, F, 10, 2.2f, 2f)),
                Wave(WaveType.Normal, Group(N, F, 4, 1.6f), Group(N, W, 4, 1.6f, 0.5f), Group(N, G, 4, 1.6f, 1f),
                    Group(R, F, 5, 0.45f, 5f), Group(R, W, 5, 0.45f, 9f), Group(R, G, 4, 0.45f, 13f),
                    Group(T, F, 4, 2.6f, 2f), Group(T, W, 3, 2.6f, 3f), Group(T, G, 3, 2.6f, 4f)),
                // 20: 보스 — 40마리 + 대식가 킹
                Wave(WaveType.Boss, Group(N, F, 5, 1.8f), Group(N, W, 5, 1.8f, 0.6f), Group(N, G, 5, 1.8f, 1.2f),
                    Group(R, F, 5, 0.5f, 6f), Group(R, W, 5, 0.5f, 10f), Group(R, G, 5, 0.5f, 14f),
                    Group(T, F, 4, 3f, 2f), Group(T, W, 3, 3f, 3f), Group(T, G, 3, 3f, 4f),
                    Group(EnemyKind.Boss, F, 1, 1f, 18f)),
            };
            EditorUtility.SetDirty(table);
            return table;
        }

        static WaveDefinition Wave(WaveType type, params SpawnGroup[] groups)
            => new() { type = type, groups = new List<SpawnGroup>(groups) };

        static SpawnGroup Group(EnemyKind kind, Element element, int count, float interval, float delay = 0f)
            => new() { kind = kind, element = element, count = count, interval = interval, startDelay = delay };
    }
}
