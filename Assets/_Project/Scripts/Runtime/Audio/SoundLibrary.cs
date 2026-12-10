using System;
using UnityEngine;

namespace MonsterKitchen.Audio
{
    public enum SoundId
    {
        UiClick, Pickup, Place, Chop, ChopDone, Sizzle, Bubble, CookDone, BurnWarning, Burnt,
        Deliver, DeliverRush, Trash, Portal, Summon, Evolve, ShootFire, ShootWater, ShootLeaf,
        Hit, HitStrong, EnemyDie, Explosion, Slow, Root, RestaurantHit, WaveStart, RushAlarm,
        BossRoar, WaveClear, Victory, Defeat, Chat, Join, Error, SkillFocus, SkillRally,
    }

    public enum MusicId
    {
        None,
        Menu,
        Game,
        Rush,
    }

    /// <summary>효과음/배경음악 목록. 같은 이름의 파일을 실제 음원으로 바꾸거나, 이 에셋에서 음량을 조정한다.</summary>
    [CreateAssetMenu(menuName = "Monster Kitchen/Sound Library", fileName = "SoundLibrary")]
    public class SoundLibrary : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            public SoundId id;
            public AudioClip clip;
            [Range(0f, 1.5f)] public float volume = 1f;
            [Tooltip("같은 소리가 이 시간 안에 또 나오면 생략한다(많은 적이 동시에 맞을 때 등)")]
            [Min(0)] public float cooldown = 0.03f;
            [Tooltip("재생할 때마다 음높이를 조금씩 바꿔 반복감을 줄인다")]
            [Range(0f, 0.3f)] public float pitchJitter = 0.05f;
        }

        [Serializable]
        public class MusicEntry
        {
            public MusicId id;
            public AudioClip clip;
            [Range(0f, 1f)] public float volume = 0.7f;
        }

        public Entry[] sounds = Array.Empty<Entry>();
        public MusicEntry[] music = Array.Empty<MusicEntry>();

        public Entry Find(SoundId id)
        {
            foreach (var entry in sounds)
            {
                if (entry.id == id)
                    return entry;
            }
            return null;
        }

        public MusicEntry Find(MusicId id)
        {
            foreach (var entry in music)
            {
                if (entry.id == id)
                    return entry;
            }
            return null;
        }
    }
}
