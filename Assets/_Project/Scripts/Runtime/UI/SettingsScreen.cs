using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MonsterKitchen.UI
{
    /// <summary>설정 화면: 소리, 마이크/상대 음성 음량, 음소거, 음성 채팅 방식, 전체 화면.</summary>
    public class SettingsScreen : MonoBehaviour
    {
        [SerializeField] Slider master;
        [SerializeField] Slider music;
        [SerializeField] Slider sfx;
        [SerializeField] Slider mic;
        [SerializeField] Slider voice;
        [SerializeField] Toggle micMuted;
        [SerializeField] Toggle pushToTalk;
        [SerializeField] Toggle alwaysOn;
        [SerializeField] Toggle fullscreen;
        [SerializeField] TMP_Text voiceStatus;
        [SerializeField] Button closeButton;

        public event Action Closed;

        /// <summary>음성 채팅 상태 문구를 알려 주는 함수(음성 채팅 쪽에서 넣는다).</summary>
        public static Func<string> VoiceStatusProvider { get; set; }

        bool m_Applying;

        void Awake()
        {
            master.onValueChanged.AddListener(v => { if (!m_Applying) GameSettings.MasterVolume = v; });
            music.onValueChanged.AddListener(v => { if (!m_Applying) GameSettings.MusicVolume = v; });
            sfx.onValueChanged.AddListener(v => { if (!m_Applying) GameSettings.SfxVolume = v; });
            mic.onValueChanged.AddListener(v => { if (!m_Applying) GameSettings.MicVolume = v; });
            voice.onValueChanged.AddListener(v => { if (!m_Applying) GameSettings.VoiceVolume = v; });
            micMuted.onValueChanged.AddListener(v => { if (!m_Applying) GameSettings.MicMuted = v; });
            pushToTalk.onValueChanged.AddListener(v => { if (!m_Applying && v) SetMode(VoiceMode.PushToTalk); });
            alwaysOn.onValueChanged.AddListener(v => { if (!m_Applying && v) SetMode(VoiceMode.AlwaysOn); });
            fullscreen.onValueChanged.AddListener(v => { if (!m_Applying) GameSettings.Fullscreen = v; });
            closeButton.onClick.AddListener(Close);
        }

        void SetMode(VoiceMode mode)
        {
            GameSettings.VoiceMode = mode;
            Load();
        }

        void OnEnable() => Load();

        void Load()
        {
            m_Applying = true;
            master.value = GameSettings.MasterVolume;
            music.value = GameSettings.MusicVolume;
            sfx.value = GameSettings.SfxVolume;
            mic.value = GameSettings.MicVolume;
            voice.value = GameSettings.VoiceVolume;
            micMuted.isOn = GameSettings.MicMuted;
            pushToTalk.isOn = GameSettings.VoiceMode == VoiceMode.PushToTalk;
            alwaysOn.isOn = GameSettings.VoiceMode == VoiceMode.AlwaysOn;
            fullscreen.isOn = GameSettings.Fullscreen;
            m_Applying = false;
        }

        void Update()
        {
            if (voiceStatus != null)
                voiceStatus.text = VoiceStatusProvider != null ? VoiceStatusProvider() : "음성 채팅: 준비 안 됨";
            if (EscapeKey.TryConsume())
                Close();
        }

        void Close()
        {
            gameObject.SetActive(false);
            Closed?.Invoke();
        }
    }
}
