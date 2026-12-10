using System;
using System.Collections.Generic;
using UnityEngine;

namespace MonsterKitchen.Data
{
    public enum WaveType : byte
    {
        Normal,
        /// <summary>적이 몰려오는 웨이브. 납품 보상 2배, 한 웨이브 전에 경보</summary>
        Rush,
        /// <summary>마지막 보스 웨이브</summary>
        Boss,
    }

    /// <summary>같은 종류·속성의 적을 일정 간격으로 내보내는 묶음</summary>
    [Serializable]
    public class SpawnGroup
    {
        public EnemyKind kind;
        public Element element;
        [Min(1)] public int count = 5;
        [Tooltip("한 마리씩 나오는 간격(초)")]
        [Min(0.1f)] public float interval = 1.2f;
        [Tooltip("웨이브 시작 후 이 묶음이 나오기 시작하는 시간(초)")]
        [Min(0)] public float startDelay;
    }

    [Serializable]
    public class WaveDefinition
    {
        public WaveType type;
        public List<SpawnGroup> groups = new();

        /// <summary>적 수 배율을 적용한 묶음의 마릿수(보스는 늘리지 않는다)</summary>
        public static int ScaledCount(SpawnGroup group, float scale)
            => group.kind == EnemyKind.Boss ? group.count : Mathf.Max(1, Mathf.RoundToInt(group.count * scale));

        public int EnemyCount(float scale = 1f)
        {
            int total = 0;
            foreach (var group in groups)
                total += ScaledCount(group, scale);
            return total;
        }

        public int CountOf(Element element, float scale = 1f)
        {
            int total = 0;
            foreach (var group in groups)
            {
                if (group.element == element && group.kind != EnemyKind.Boss)
                    total += ScaledCount(group, scale);
            }
            return total;
        }

        public bool HasBoss => groups.Exists(g => g.kind == EnemyKind.Boss);

        /// <summary>마지막 적이 나오는 시간(초)</summary>
        public float SpawnDuration
        {
            get
            {
                float end = 0f;
                foreach (var group in groups)
                    end = Mathf.Max(end, group.startDelay + (group.count - 1) * group.interval);
                return end;
            }
        }
    }

    /// <summary>한 판(20웨이브)의 웨이브 구성. 적 수와 등장 시점은 이 에셋에서 조정한다(기획서 5.3).</summary>
    [CreateAssetMenu(menuName = "Monster Kitchen/Wave Table", fileName = "WaveTable")]
    public class WaveTable : ScriptableObject
    {
        public List<WaveDefinition> waves = new();

        public int Count => waves.Count;

        /// <summary>1부터 시작하는 웨이브 번호로 찾는다.</summary>
        public WaveDefinition Get(int waveNumber)
            => waveNumber >= 1 && waveNumber <= waves.Count ? waves[waveNumber - 1] : null;
    }
}
