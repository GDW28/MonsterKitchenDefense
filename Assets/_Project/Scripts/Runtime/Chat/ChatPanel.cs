using System.Collections.Generic;
using MonsterKitchen.Player;
using MonsterKitchen.UI;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MonsterKitchen.Chat
{
    /// <summary>
    /// 왼쪽 아래 채팅창(기획서 7.2): 최근 메시지 5줄, 몇 초 뒤 흐려짐, Enter로 입력/보내기, 빠른 문구, 마이크 아이콘.
    /// </summary>
    public class ChatPanel : MonoBehaviour
    {
        [Header("메시지")]
        [SerializeField] TMP_Text[] lines = new TMP_Text[5];
        [SerializeField] float visibleSeconds = 9f;
        [SerializeField] float fadeSeconds = 1.5f;

        [Header("입력")]
        [SerializeField] GameObject inputRoot;
        [SerializeField] TMP_InputField input;
        [SerializeField] Button[] quickButtons;
        [SerializeField] string[] quickPhrases = { "주방으로 와!", "방어 맵 부탁해!", "음식 더 필요해!", "좋아요!" };

        [Header("평소 표시")]
        [SerializeField] GameObject idleBar;
        [SerializeField] Image micIcon;
        [SerializeField] TMP_Text micLabel;
        [SerializeField] Sprite micSprite;
        [SerializeField] Sprite micOffSprite;

        struct Entry
        {
            public string Text;
            public float Time;
        }

        readonly List<Entry> m_Entries = new();
        int m_ClosedFrame = -1;
        bool m_Open;

        void Awake()
        {
            input.onSubmit.AddListener(OnSubmit);
            input.characterLimit = ChatManager.MaxLength;
            for (int i = 0; i < quickButtons.Length && i < quickPhrases.Length; i++)
            {
                string phrase = quickPhrases[i];
                quickButtons[i].GetComponentInChildren<TMP_Text>().text = phrase;
                quickButtons[i].onClick.AddListener(() =>
                {
                    ChatManager.Instance?.Send(phrase);
                    Close();
                });
            }
            SetOpen(false);
        }

        void OnEnable() => ChatManager.LineAdded += OnLine;

        void OnDisable()
        {
            ChatManager.LineAdded -= OnLine;
            if (m_Open)
                Close();
        }

        void OnLine(ChatLine line)
        {
            string text = line.PlayerIndex < 0
                ? $"<color=#BFB3B0><i>{line.Text}</i></color>"
                : $"<color=#{ColorUtility.ToHtmlStringRGB(Palette.PlayerColor(line.PlayerIndex))}>{(line.PlayerIndex == 0 ? "요리사 A" : "요리사 B")}</color>  {line.Text}";
            m_Entries.Add(new Entry { Text = text, Time = Time.unscaledTime });
            if (m_Entries.Count > lines.Length)
                m_Entries.RemoveAt(0);
            Redraw();
        }

        void Redraw()
        {
            // 아래 줄이 가장 최근 메시지
            for (int i = 0; i < lines.Length; i++)
            {
                int entry = m_Entries.Count - lines.Length + i;
                lines[i].text = entry >= 0 ? m_Entries[entry].Text : string.Empty;
            }
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (m_Open)
            {
                if (EscapeKey.TryConsume())
                    Close();
            }
            else if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
                     && Time.frameCount != m_ClosedFrame && PlayerController.Local != null)
            {
                Open();
            }

            // 오래된 메시지는 흐려진다(입력 중에는 모두 보인다).
            for (int i = 0; i < lines.Length; i++)
            {
                int entry = m_Entries.Count - lines.Length + i;
                float alpha = 0f;
                if (entry >= 0)
                {
                    float age = Time.unscaledTime - m_Entries[entry].Time;
                    alpha = m_Open ? 1f : age < visibleSeconds ? 1f : Mathf.Clamp01(1f - (age - visibleSeconds) / fadeSeconds);
                }
                lines[i].alpha = alpha;
            }

            UpdateMic();
        }

        void UpdateMic()
        {
            var voice = VoiceChat.Instance;
            bool ready = voice != null && voice.Status == VoiceChat.State.Ready;
            bool talking = ready && voice.IsTransmitting;
            micIcon.sprite = !ready || GameSettings.MicMuted ? micOffSprite : micSprite;
            float pulse = talking ? 0.8f + Mathf.Sin(Time.unscaledTime * 10f) * 0.2f : 1f;
            micIcon.color = talking ? Palette.Good * pulse : ready ? Palette.Cream : Palette.Disabled;
            micLabel.text = !ready ? "<b>Enter</b> 채팅"
                : GameSettings.MicMuted ? "마이크 꺼짐 · <b>Enter</b> 채팅"
                : GameSettings.VoiceMode == VoiceMode.AlwaysOn ? "음성 켜짐 · <b>Enter</b> 채팅"
                : talking ? "말하는 중…" : "<b>V</b> 말하기 · <b>Enter</b> 채팅";
        }

        void Open() => SetOpen(true);

        void Close()
        {
            m_ClosedFrame = Time.frameCount;
            SetOpen(false);
        }

        void SetOpen(bool open)
        {
            m_Open = open;
            inputRoot.SetActive(open);
            idleBar.SetActive(!open);
            PlayerInputReader.IsTyping = open;
            if (open)
            {
                input.text = string.Empty;
                input.Select();
                input.ActivateInputField();
            }
            else if (input.isFocused)
            {
                input.DeactivateInputField();
            }
        }

        void OnSubmit(string text)
        {
            if (!string.IsNullOrWhiteSpace(text))
                ChatManager.Instance?.Send(text);
            Close();
        }
    }
}
