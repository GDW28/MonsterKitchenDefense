using System.Collections;
using System.Collections.Generic;
using System.IO;
using MonsterKitchen.Chat;
using MonsterKitchen.Network;
using MonsterKitchen.Player;
using Unity.Services.Vivox;
using UnityEngine;

namespace MonsterKitchen.Debugging
{
    /// <summary>온라인(Unity Cloud) 자동 시험. 두 창을 -mkd-relay 파일 로 띄운다.</summary>
    public partial class AutoTestDriver
    {
        /// <summary>참가 코드(Relay) 접속 → 이동 동기화 → 같은 음성 채널 입장 → Vivox 글자 채팅 왕복</summary>
        IEnumerator ScenarioOnline()
        {
            var received = new List<ChatLine>();
            System.Action<ChatLine> record = line => received.Add(line);
            ChatManager.LineAdded += record;
            try
            {
                yield return SetupGame(lobbyShot: true);
                var connection = ConnectionManager.Instance;
                Check("joined by code over Relay", connection.Mode == ConnectionMode.Relay && connection.JoinCode?.Length >= 6,
                    $"mode={connection.Mode} code length={connection.JoinCode?.Length ?? 0}");

                // 상대가 움직이면 내 화면에서도 움직인다.
                var mate = Remote();
                Vector3 mateBefore = mate != null ? mate.transform.position : Vector3.zero;
                yield return Sync("ready to move");
                yield return Hold(IsHost ? Vector2.right : Vector2.up, 1.2f);
                yield return new WaitForSeconds(1.5f);
                Check("teammate moved on my screen", mate != null && (mate.transform.position - mateBefore).magnitude > 2f,
                    mate != null ? $"{(mate.transform.position - mateBefore).magnitude:F2}" : "no teammate");

                var voice = VoiceChat.Instance;
                yield return WaitUntil("voice channel joined", () => voice.Status is VoiceChat.State.Ready or VoiceChat.State.Failed, 45f);
                Check("voice ready", voice.Status == VoiceChat.State.Ready, $"{voice.Status} {voice.Problem}");
                yield return Sync("voice checked");
                if (voice.Status == VoiceChat.State.Ready)
                {
                    string channel = ChatManager.Instance.VoiceChannelName;
                    yield return WaitUntil("both in the voice channel", () =>
                        VivoxService.Instance.ActiveChannels.TryGetValue(channel, out var participants) && participants.Count == 2, 20f);
                    Check("microphone closed until V is held", !voice.IsTransmitting && VivoxService.Instance.IsInputDeviceMuted);
                }
                Log($"Voice status: {voice.Status} ({UI.SettingsScreen.VoiceStatusProvider?.Invoke()})");
                yield return Sync("voice channel");

                // 음성 채널에 들어가 있으면 글자 채팅도 Vivox로 오간다(내 글도 채널을 거쳐 돌아온다).
                if (IsHost)
                    ChatManager.Instance.Send("온라인 시험 A");
                yield return WaitUntil("A's chat arrived", () => received.Exists(l => l.PlayerIndex == 0 && l.Text.Contains("온라인 시험 A")), 10f);
                yield return Sync("A chat");
                if (!IsHost)
                    ChatManager.Instance.Send("온라인 시험 B");
                yield return WaitUntil("B's chat arrived", () => received.Exists(l => l.PlayerIndex == 1 && l.Text.Contains("온라인 시험 B")), 10f);
                yield return new WaitForSeconds(0.5f);
                yield return Shot("online");
                yield return Sync("B chat");
            }
            finally
            {
                ChatManager.LineAdded -= record;
            }
        }

        /// <summary>
        /// 동료 게임이 갑자기 꺼진 뒤(강제 종료) 게임을 새로 켜서 같은 참가 코드로 돌아온다.
        /// 호스트와 처음 참가자는 crash, 새로 켠 참가자는 crashback으로 띄운다.
        /// </summary>
        IEnumerator ScenarioCrash()
        {
            yield return SetupGame();
            if (!IsHost)
            {
                yield return new WaitForSeconds(2f);
                Log("Killing this game on purpose");
                System.Diagnostics.Process.GetCurrentProcess().Kill();
                yield break;
            }
            float start = Time.realtimeSinceStartup;
            yield return WaitUntil("noticed the teammate vanished", () => PlayerController.All.Count == 1, 60f);
            Log($"Teammate gone after {Time.realtimeSinceStartup - start:F0}s");
            Check("game keeps running alone", Game.GameManager.Instance.CurrentPhase == Game.GamePhase.Playing);
            yield return WaitUntil("teammate came back", () => PlayerController.All.Count == 2, 150f);
            Log($"Teammate back after {Time.realtimeSinceStartup - start:F0}s");
            yield return new WaitForSeconds(1f);
            Check("returned player is B", Remote() != null && Remote().PlayerIndex.Value == 1);
            yield return Sync("after crash");
            yield return VoiceTogether();
        }

        IEnumerator ScenarioCrashBack()
        {
            yield return WaitUntil("joined again with the same code", () => ConnectionManager.Instance.State == ConnectionState.Connected
                && PlayerController.Local != null && Game.GameManager.Instance.IsSpawned, 180f);
            PlayerController.Local.Input.Scripted = true;
            yield return new WaitForSeconds(1f);
            Check("still playing", Game.GameManager.Instance.CurrentPhase == Game.GamePhase.Playing);
            Check("came back as B", PlayerController.Local.PlayerIndex.Value == 1);
            yield return Sync("after crash");
            yield return VoiceTogether();
        }

        /// <summary>(온라인일 때) 두 사람이 같은 음성 채널에 들어와 있고, 글자 채팅이 양쪽에 보인다.</summary>
        IEnumerator VoiceTogether()
        {
            if (!UgsAuth.IsProjectLinked)
                yield break;
            var voice = VoiceChat.Instance;
            yield return WaitUntil("voice connected again", () => voice.TextReady, 45f);
            yield return Sync("voice again");
            var received = new List<ChatLine>();
            System.Action<ChatLine> record = line => received.Add(line);
            ChatManager.LineAdded += record;
            yield return Sync("listening");
            ChatManager.Instance.Send(IsHost ? "다시 만난 A" : "다시 만난 B");
            yield return WaitUntil("both chat lines arrived", () =>
                received.Exists(l => l.PlayerIndex == 0 && l.Text.Contains("다시 만난 A")) && received.Exists(l => l.PlayerIndex == 1 && l.Text.Contains("다시 만난 B")), 10f);
            ChatManager.LineAdded -= record;
            yield return Sync("chat again");
        }

        /// <summary>(온라인일 때) 방을 나가면 음성 채널에서도 나가고 마이크가 닫힌다.</summary>
        IEnumerator VoiceLeft()
        {
            if (!UgsAuth.IsProjectLinked)
                yield break;
            // 음성 채널에 들어가는 도중에 방을 나갔으면, 들어간 다음에 다시 나가느라 조금 걸린다.
            var voice = VoiceChat.Instance;
            yield return WaitUntil("voice channel left with the room", () =>
                voice.Status == VoiceChat.State.Off && VivoxService.Instance.ActiveChannels.Count == 0, 20f);
            Check("microphone closed outside the room", !voice.IsTransmitting && VivoxService.Instance.IsInputDeviceMuted);
        }

        /// <summary>
        /// 방을 닫고 새 방을 만들어 새 참가 코드로 다시 만난다. 두 번째 방은 동료가 만들고(호스트가 바뀐다), 세 번째 방은 처음 호스트가 만든다.
        /// </summary>
        IEnumerator ScenarioRehost()
        {
            yield return SetupGame();
            yield return VoiceTogether();
            yield return NextRoom();
            // 이번에는 음성이 연결되기를 기다리지 않고 곧바로 방을 닫는다.
            yield return NextRoom();
            yield return VoiceTogether();
        }

        /// <summary>호스트가 방을 닫으면, 이번에는 동료가 호스트가 되어 새 방을 만들고 새 게임을 시작한다.</summary>
        IEnumerator NextRoom()
        {
            var connection = ConnectionManager.Instance;
            string oldCode = connection.JoinCode;
            string file = LaunchArgs.RelayCodeFile;
            yield return Sync("ready to close the room");
            yield return new WaitForSeconds(0.5f);
            if (IsHost)
                _ = connection.LeaveAsync();
            yield return WaitUntil("room closed", () => connection.State == ConnectionState.Offline && PlayerController.Local == null, 30f);
            yield return VoiceLeft();
            yield return new WaitForSeconds(2f);

            s_RolesSwapped = !s_RolesSwapped;
            if (IsHost)
            {
                _ = connection.HostRelayAsync();
                yield return WaitUntil("new room", () => connection.State == ConnectionState.Connected && !string.IsNullOrEmpty(connection.JoinCode), 30f);
                Check("new room has a new code", connection.JoinCode != oldCode);
                File.WriteAllText(file + ".tmp", connection.JoinCode);
                File.Delete(file);
                File.Move(file + ".tmp", file);
            }
            else
            {
                // 코드를 잘못 입력해도 다시 입력하면 들어갈 수 있다.
                string notice = null;
                System.Action<string> listen = message => notice = message;
                connection.Notice += listen;
                var wrong = connection.JoinRelayAsync("WWWWWW");
                yield return WaitUntil("wrong code refused", () => wrong.IsCompleted && connection.State == ConnectionState.Offline, 30f);
                connection.Notice -= listen;
                Check("wrong code explained", notice != null && notice.Contains("코드를 확인"), notice);

                string code = null;
                yield return WaitUntil("got the new code", () => (code = TryRead(file)) != null && code != oldCode, 40f);
                _ = connection.JoinRelayAsync(code);
            }
            m_SyncStep = 0;
            yield return SetupGame();
        }

        static string TryRead(string file)
        {
            try
            {
                return File.Exists(file) ? File.ReadAllText(file) : null;
            }
            catch (System.Exception e) when (e is IOException or System.UnauthorizedAccessException)
            {
                // 상대가 막 쓰거나 지우는 중이다.
                return null;
            }
        }
    }
}
