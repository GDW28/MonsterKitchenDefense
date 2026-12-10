using System;
using UnityEngine;

namespace MonsterKitchen
{
    public enum VoiceMode
    {
        /// <summary>V를 누르고 있는 동안만 말하기</summary>
        PushToTalk,
        /// <summary>항상 켜기</summary>
        AlwaysOn,
    }

    /// <summary>
    /// 플레이어 설정(이 PC에만 저장). 설정 화면에서 바꾸고 소리/음성 채팅이 읽어 간다(기획서 7.1 설정).
    /// </summary>
    public static class GameSettings
    {
        const string Prefix = "mkd.";

        public static event Action Changed;

        public static float MasterVolume { get => Get("master", 0.9f); set => Set("master", value); }
        public static float MusicVolume { get => Get("music", 0.6f); set => Set("music", value); }
        public static float SfxVolume { get => Get("sfx", 0.8f); set => Set("sfx", value); }
        /// <summary>내 마이크 음량</summary>
        public static float MicVolume { get => Get("mic", 0.8f); set => Set("mic", value); }
        /// <summary>상대 음성 음량</summary>
        public static float VoiceVolume { get => Get("voice", 0.9f); set => Set("voice", value); }
        public static bool MicMuted { get => GetBool("micMuted", false); set => SetBool("micMuted", value); }
        public static VoiceMode VoiceMode { get => (VoiceMode)PlayerPrefs.GetInt(Prefix + "voiceMode", 0); set { PlayerPrefs.SetInt(Prefix + "voiceMode", (int)value); Save(); } }

        public static bool Fullscreen
        {
            get => Screen.fullScreenMode != FullScreenMode.Windowed;
            set
            {
                if (value)
                    Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
                else
                    Screen.SetResolution(1600, 900, FullScreenMode.Windowed);
                Changed?.Invoke();
            }
        }

        static float Get(string key, float fallback) => PlayerPrefs.GetFloat(Prefix + key, fallback);
        static bool GetBool(string key, bool fallback) => PlayerPrefs.GetInt(Prefix + key, fallback ? 1 : 0) == 1;

        static void Set(string key, float value)
        {
            PlayerPrefs.SetFloat(Prefix + key, Mathf.Clamp01(value));
            Save();
        }

        static void SetBool(string key, bool value)
        {
            PlayerPrefs.SetInt(Prefix + key, value ? 1 : 0);
            Save();
        }

        static void Save()
        {
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
