using System;
using MonsterKitchen.Player;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace MonsterKitchen.Chat
{
    public struct ChatLine
    {
        /// <summary>보낸 플레이어 번호(0=A, 1=B). 시스템 안내는 -1</summary>
        public int PlayerIndex;
        public string Text;
    }

    /// <summary>
    /// 텍스트 채팅. Vivox 채널에 들어가 있으면 Vivox로 보내고(기획서 8.3: 게임 동기화와 별도),
    /// 그렇지 않으면 Netcode 메시지로 대신 보낸다. 음성 채널 이름도 호스트가 여기서 정해 알려 준다.
    /// </summary>
    public class ChatManager : NetworkBehaviour
    {
        public const int MaxLength = 60;

        public static ChatManager Instance { get; private set; }
        public static event Action<ChatLine> LineAdded;

        /// <summary>두 플레이어가 함께 들어갈 Vivox 채널 이름(방마다 다르다)</summary>
        public readonly NetworkVariable<FixedString64Bytes> VoiceChannel = new();

        public string VoiceChannelName => IsSpawned && VoiceChannel.Value.Length > 0 ? VoiceChannel.Value.ToString() : null;

        void Awake()
        {
            Instance = this;
        }

        public override void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            base.OnDestroy();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
                VoiceChannel.Value = "mkd" + Guid.NewGuid().ToString("N").Substring(0, 16);
            VoiceChat.TextReceived += OnVivoxText;
        }

        public override void OnNetworkDespawn()
        {
            VoiceChat.TextReceived -= OnVivoxText;
        }

        /// <summary>내 채팅을 보낸다. 빈 문자열이면 무시한다.</summary>
        public void Send(string text)
        {
            text = Sanitize(text);
            if (text.Length == 0 || !IsSpawned)
                return;
            var voice = VoiceChat.Instance;
            if (voice != null && voice.TextReady)
                voice.SendText(text);
            else
                SendRpc(text);
        }

        /// <summary>내 화면에만 보이는 안내 문구(동료 참가 등)</summary>
        public static void PostSystem(string text)
        {
            LineAdded?.Invoke(new ChatLine { PlayerIndex = -1, Text = text });
        }

        /// <summary>
        /// 글자 수를 줄이고 TextMeshPro 서식 태그를 막는다(상대 화면 글자 모양을 바꾸지 못하게).
        /// </summary>
        public static string Sanitize(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return string.Empty;
            text = text.Trim().Replace('\n', ' ').Replace('\r', ' ').Replace("<", "‹").Replace(">", "›");
            return text.Length > MaxLength ? text.Substring(0, MaxLength) : text;
        }

        void OnVivoxText(int playerIndex, string text)
        {
            LineAdded?.Invoke(new ChatLine { PlayerIndex = playerIndex, Text = Sanitize(text) });
        }

        [Rpc(SendTo.Server)]
        void SendRpc(FixedString512Bytes text, RpcParams rpcParams = default)
        {
            var player = PlayerController.FindByClient(rpcParams.Receive.SenderClientId);
            if (player == null)
                return;
            BroadcastRpc((byte)player.PlayerIndex.Value, text);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void BroadcastRpc(byte playerIndex, FixedString512Bytes text)
        {
            LineAdded?.Invoke(new ChatLine { PlayerIndex = playerIndex, Text = Sanitize(text.ToString()) });
        }
    }
}
