using System;
using System.Threading.Tasks;
using MonsterKitchen.Network;
using MonsterKitchen.Player;
using Unity.Services.Vivox;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MonsterKitchen.Chat
{
    /// <summary>
    /// Vivox 음성·텍스트 채팅(기획서 3.7, 8.1). 같은 방의 두 플레이어가 호스트가 정한 채널에 들어간다.
    /// UGS(Unity Cloud 프로젝트)가 연결되지 않았으면 음성은 꺼지고 텍스트 채팅은 Netcode로 대신 보낸다.
    /// </summary>
    public class VoiceChat : MonoBehaviour
    {
        public enum State
        {
            Off,
            Unavailable,
            Connecting,
            Ready,
            Failed,
        }

        public static VoiceChat Instance { get; private set; }

        /// <summary>(보낸 사람 플레이어 번호, 내용)</summary>
        public static event Action<int, string> TextReceived;

        public State Status { get; private set; } = State.Off;
        public string Problem { get; private set; }
        public bool IsTransmitting { get; private set; }

        string m_Channel;
        string m_JoiningChannel;
        /// <summary>채널에 들어가거나 나가는 중. 끝날 때까지 다음 일을 시작하지 않는다.</summary>
        bool m_Busy;
        bool m_InputMuted = true;
        bool m_Subscribed;

        /// <summary>음성 연결에 실패하면 이만큼 쉬었다가 다시 시도한다(초).</summary>
        const float RetryDelay = 15f;
        float m_NextTryTime;

        /// <summary>
        /// 글을 Vivox로 보내도 되는지. 동료가 음성 채널에 없으면 Vivox로 보낸 글이 동료에게 가지 않으므로 Netcode로 보내야 한다.
        /// </summary>
        public bool TextReady => Status == State.Ready && m_Channel != null && IsTeammateInChannel();

        void Awake()
        {
            Instance = this;
            UI.SettingsScreen.VoiceStatusProvider = DescribeStatus;
        }

        void OnEnable() => GameSettings.Changed += ApplyVolumes;
        void OnDisable() => GameSettings.Changed -= ApplyVolumes;

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            Unsubscribe();
        }

        string DescribeStatus() => Status switch
        {
            State.Ready => GameSettings.VoiceMode == VoiceMode.PushToTalk
                ? "음성 채팅: 연결됨 — V를 누르고 있는 동안 말해요" : "음성 채팅: 연결됨 — 항상 켜기",
            State.Connecting => "음성 채팅: 연결하는 중…",
            State.Unavailable => "음성 채팅: 사용할 수 없음 (Unity Cloud 프로젝트 연결 필요) · 텍스트 채팅은 가능",
            State.Failed => "음성 채팅: 연결하지 못했어요. 잠시 뒤 다시 시도해요 · 텍스트 채팅은 가능",
            _ => "음성 채팅: 방에 들어가면 연결돼요",
        };

        // ---------------------------------------------------------------- 채널 입장/퇴장

        void Update()
        {
            var connection = ConnectionManager.Instance;
            bool inRoom = connection != null && connection.State == ConnectionState.Connected && PlayerController.Local != null;
            string wanted = inRoom ? ChatManager.Instance?.VoiceChannelName : null;

            if (wanted == null)
            {
                // 다음 방에서는 기다리지 않고 바로 연결해 본다.
                m_NextTryTime = 0f;
                if (m_Channel == null && !m_Busy && Status is State.Failed or State.Connecting)
                    Status = State.Off;
            }
            // 한 번에 하나씩 하고, 끝나면 지금 있는 방과 다시 견줘 본다(들어가는 도중에 방을 나갔으면 이어서 채널에서도 나간다).
            if (!m_Busy && wanted != m_Channel)
            {
                if (wanted == null)
                    _ = LeaveAsync();
                else if (Time.unscaledTime >= m_NextTryTime)
                    _ = JoinAsync(wanted);
            }

            UpdateTransmit();
        }

        async Task JoinAsync(string channel)
        {
            m_NextTryTime = Time.unscaledTime + RetryDelay;
            if (!UgsAuth.IsProjectLinked)
            {
                Status = State.Unavailable;
                return;
            }
            m_Busy = true;
            m_Channel = null;
            m_JoiningChannel = channel;
            Status = State.Connecting;
            try
            {
                await UgsAuth.EnsureSignedInAsync();
                var vivox = VivoxService.Instance;
                if (vivox == null)
                    throw new InvalidOperationException("Vivox 서비스가 없습니다");
                if (!vivox.IsLoggedIn)
                {
                    await vivox.InitializeAsync();
                    await vivox.LoginAsync();
                }
                Subscribe();
                // 예전 방의 채널이 남아 있으면 먼저 나간다.
                await vivox.LeaveAllChannelsAsync();
                // 들어가는 순간 목소리가 새어 나가지 않도록 마이크부터 닫는다(V를 눌러야 열린다).
                vivox.MuteInputDevice();
                m_InputMuted = true;
                await vivox.JoinGroupChannelAsync(channel, ChatCapability.TextAndAudio);
                m_Channel = channel;
                ApplyVolumes();
                Status = State.Ready;
                GameLog.Info("Vivox channel joined: " + channel);
            }
            catch (Exception e)
            {
                m_NextTryTime = Time.unscaledTime + RetryDelay;
                Problem = e.Message.Length > 40 ? e.Message.Substring(0, 40) + "…" : e.Message;
                Status = UgsAuth.IsProjectLinked ? State.Failed : State.Unavailable;
                GameLog.Warn("Vivox unavailable: " + e.Message);
            }
            finally
            {
                m_JoiningChannel = null;
                m_Busy = false;
            }
        }

        async Task LeaveAsync()
        {
            m_Busy = true;
            string channel = m_Channel;
            m_Channel = null;
            IsTransmitting = false;
            Status = State.Off;
            try
            {
                // 나가는 동안에도 목소리가 예전 방으로 가지 않도록 마이크부터 닫는다.
                SetInputMuted(true);
                await VivoxService.Instance.LeaveAllChannelsAsync();
                GameLog.Info("Vivox channel left: " + channel);
            }
            catch (Exception e)
            {
                GameLog.Warn("Vivox leave failed: " + e.Message);
            }
            finally
            {
                m_Busy = false;
            }
        }

        void Subscribe()
        {
            if (m_Subscribed)
                return;
            VivoxService.Instance.ChannelMessageReceived += OnChannelMessage;
            VivoxService.Instance.ChannelLeft += OnChannelLeft;
            m_Subscribed = true;
        }

        void Unsubscribe()
        {
            if (!m_Subscribed)
                return;
            try
            {
                VivoxService.Instance.ChannelMessageReceived -= OnChannelMessage;
                VivoxService.Instance.ChannelLeft -= OnChannelLeft;
            }
            catch (Exception)
            {
                // 종료 중에는 서비스가 먼저 사라질 수 있다.
            }
            m_Subscribed = false;
        }

        /// <summary>인터넷이 끊겨 음성 채널에서 떨어져 나가면 잠시 뒤 다시 들어간다(스스로 나갈 때는 m_Channel이 먼저 비워진다).</summary>
        void OnChannelLeft(string channel)
        {
            if (channel != m_Channel)
                return;
            m_Channel = null;
            IsTransmitting = false;
            Status = State.Connecting;
            m_NextTryTime = Time.unscaledTime + 2f;
        }

        bool IsTeammateInChannel()
        {
            if (!VivoxService.Instance.ActiveChannels.TryGetValue(m_Channel, out var participants))
                return false;
            foreach (var participant in participants)
            {
                if (!participant.IsSelf)
                    return true;
            }
            return false;
        }

        void OnChannelMessage(VivoxMessage message)
        {
            var local = PlayerController.Local;
            if (local == null || message.ChannelName != m_Channel && message.ChannelName != m_JoiningChannel)
                return;
            // 방에는 두 사람뿐이라 내가 보낸 글이 아니면 동료의 글이다.
            int me = local.PlayerIndex.Value;
            TextReceived?.Invoke(message.FromSelf ? me : 1 - me, message.MessageText);
        }

        public async void SendText(string text)
        {
            if (!TextReady)
                return;
            try
            {
                await VivoxService.Instance.SendChannelTextMessageAsync(m_Channel, text);
            }
            catch (Exception e)
            {
                GameLog.Warn("Vivox text failed: " + e.Message);
            }
        }

        // ---------------------------------------------------------------- 말하기

        void UpdateTransmit()
        {
            if (Status != State.Ready)
            {
                IsTransmitting = false;
                SetInputMuted(true);
                return;
            }
            bool wantTalk;
            if (GameSettings.MicMuted)
                wantTalk = false;
            else if (GameSettings.VoiceMode == VoiceMode.AlwaysOn)
                wantTalk = true;
            else
                wantTalk = Keyboard.current != null && Keyboard.current.vKey.isPressed && !PlayerInputReader.IsTyping && Application.isFocused;
            IsTransmitting = wantTalk;
            SetInputMuted(!wantTalk);
        }

        void SetInputMuted(bool muted)
        {
            if (muted == m_InputMuted)
                return;
            m_InputMuted = muted;
            if (muted)
                VivoxService.Instance.MuteInputDevice();
            else
                VivoxService.Instance.UnmuteInputDevice();
        }

        void ApplyVolumes()
        {
            if (Status != State.Ready && m_Channel == null)
                return;
            // Vivox 음량은 -50~50(0이 기본).
            VivoxService.Instance.SetInputDeviceVolume(Mathf.RoundToInt(Mathf.Lerp(-50f, 20f, GameSettings.MicVolume)));
            VivoxService.Instance.SetOutputDeviceVolume(Mathf.RoundToInt(Mathf.Lerp(-50f, 20f, GameSettings.VoiceVolume * GameSettings.MasterVolume)));
        }

        /// <summary>그 플레이어가 지금 말하고 있는지(머리 위/HUD 마이크 아이콘)</summary>
        public bool IsSpeaking(int playerIndex)
        {
            var local = PlayerController.Local;
            if (Status != State.Ready || m_Channel == null || local == null)
                return false;
            if (local.PlayerIndex.Value == playerIndex)
                return IsTransmitting;
            if (!VivoxService.Instance.ActiveChannels.TryGetValue(m_Channel, out var participants))
                return false;
            foreach (var participant in participants)
            {
                if (!participant.IsSelf && participant.SpeechDetected)
                    return true;
            }
            return false;
        }
    }
}
