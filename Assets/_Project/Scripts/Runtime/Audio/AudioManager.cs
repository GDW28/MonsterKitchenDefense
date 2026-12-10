using System.Collections.Generic;
using MonsterKitchen.Player;
using MonsterKitchen.World;
using UnityEngine;

namespace MonsterKitchen.Audio
{
    /// <summary>
    /// 효과음(여러 개 동시에)과 배경음악(부드럽게 바꾸기)을 재생한다. 음량은 설정 화면 값을 따른다.
    /// 내가 있지 않은 맵에서 난 소리는 작게 들린다(두 맵이 한 씬에 있기 때문).
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [SerializeField] SoundLibrary library;
        [SerializeField] int voices = 16;
        [SerializeField] float otherMapVolume = 0.25f;
        [SerializeField] float musicFadeSeconds = 1.2f;

        readonly List<AudioSource> m_Sources = new();
        readonly Dictionary<SoundId, float> m_LastPlayed = new();
        int m_Next;

        AudioSource m_MusicA;
        AudioSource m_MusicB;
        AudioSource m_MusicActive;
        MusicId m_CurrentMusic = MusicId.None;
        float m_MusicTargetVolume;

        void Awake()
        {
            Instance = this;
            for (int i = 0; i < voices; i++)
                m_Sources.Add(CreateSource("Sfx" + i));
            m_MusicA = CreateSource("MusicA");
            m_MusicB = CreateSource("MusicB");
            m_MusicA.loop = m_MusicB.loop = true;
            m_MusicActive = m_MusicA;
        }

        AudioSource CreateSource(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            return source;
        }

        static float SfxVolume => GameSettings.MasterVolume * GameSettings.SfxVolume;
        static float MusicVolume => GameSettings.MasterVolume * GameSettings.MusicVolume;

        /// <summary>효과음 재생</summary>
        public static void Play(SoundId id, float volume = 1f)
        {
            if (Instance != null)
                Instance.PlayInternal(id, volume);
        }

        /// <summary>월드 위치에서 난 소리. 내가 다른 맵에 있으면 작게 들린다.</summary>
        public static void PlayAt(SoundId id, Vector3 position, float volume = 1f)
        {
            if (Instance == null)
                return;
            var local = PlayerController.Local;
            if (local != null)
            {
                var mine = local.GetComponent<PlayerTravel>().CurrentMap.Value;
                var where = MapArea.At(position);
                if (where != MapId.None && mine != where)
                    volume *= Instance.otherMapVolume;
            }
            Instance.PlayInternal(id, volume);
        }

        void PlayInternal(SoundId id, float volume)
        {
            var entry = library != null ? library.Find(id) : null;
            if (entry == null || entry.clip == null || volume <= 0.01f)
                return;
            float now = Time.unscaledTime;
            if (m_LastPlayed.TryGetValue(id, out float last) && now - last < entry.cooldown)
                return;
            m_LastPlayed[id] = now;

            var source = m_Sources[m_Next];
            m_Next = (m_Next + 1) % m_Sources.Count;
            source.pitch = 1f + Random.Range(-entry.pitchJitter, entry.pitchJitter);
            source.PlayOneShot(entry.clip, Mathf.Clamp01(entry.volume * volume * SfxVolume));
        }

        /// <summary>배경음악을 바꾼다(같은 곡이면 그대로 둔다).</summary>
        public static void SetMusic(MusicId id)
        {
            if (Instance != null)
                Instance.SetMusicInternal(id);
        }

        void SetMusicInternal(MusicId id)
        {
            if (id == m_CurrentMusic)
                return;
            m_CurrentMusic = id;
            var entry = library != null ? library.Find(id) : null;
            var next = m_MusicActive == m_MusicA ? m_MusicB : m_MusicA;
            if (entry != null && entry.clip != null)
            {
                next.clip = entry.clip;
                next.volume = 0f;
                next.Play();
                m_MusicTargetVolume = entry.volume;
            }
            else
            {
                next.Stop();
                m_MusicTargetVolume = 0f;
            }
            m_MusicActive = next;
        }

        void Update()
        {
            float step = Time.unscaledDeltaTime / Mathf.Max(0.05f, musicFadeSeconds);
            var inactive = m_MusicActive == m_MusicA ? m_MusicB : m_MusicA;
            inactive.volume = Mathf.MoveTowards(inactive.volume, 0f, step);
            if (inactive.volume <= 0f && inactive.isPlaying)
                inactive.Stop();
            m_MusicActive.volume = Mathf.MoveTowards(m_MusicActive.volume, m_MusicTargetVolume * MusicVolume, step);
        }
    }
}
