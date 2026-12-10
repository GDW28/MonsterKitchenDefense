using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using MonsterKitchen.Game;
using MonsterKitchen.Network;
using MonsterKitchen.Player;
using Unity.Netcode;
using UnityEngine;

namespace MonsterKitchen.Debugging
{
    /// <summary>
    /// 실행 인자 -mkd-autotest 시나리오 로 켜지는 자동 테스트.
    /// 한 PC에서 호스트/클라이언트 창 두 개를 띄워 접속 → 준비 → 시작 → 조작을 자동으로 해 보고 로그와 스크린샷을 남긴다.
    /// 로그 형식: "[MKD] [Test] ..." / 결과: "[MKD] [Test] PASS 이름" 또는 "FAIL 이름: 이유"
    /// </summary>
    public partial class AutoTestDriver : MonoBehaviour
    {
        string m_Scenario;
        string m_ShotDir;
        int m_Failures;
        readonly Dictionary<string, Func<IEnumerator>> m_Scenarios = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (string.IsNullOrEmpty(LaunchArgs.AutoTestScenario))
                return;
            var go = new GameObject("AutoTestDriver");
            DontDestroyOnLoad(go);
            go.AddComponent<AutoTestDriver>();
        }

        void Awake()
        {
            m_Scenario = LaunchArgs.AutoTestScenario;
            m_ShotDir = LaunchArgs.Get("-mkd-shots", Path.Combine(Application.persistentDataPath, "AutoTest"));
            Directory.CreateDirectory(m_ShotDir);
            RegisterScenarios();
        }

        IEnumerator Start()
        {
            Log($"Scenario '{m_Scenario}' role={(LaunchArgs.AutoHost ? "host" : "client")}");
            if (!m_Scenarios.TryGetValue(m_Scenario, out var scenario))
            {
                Fail("scenario", "unknown scenario " + m_Scenario);
                Quit();
                yield break;
            }

            float timeout = LaunchArgs.GetInt("-mkd-timeout", 120);
            var routine = StartCoroutine(Guard(scenario()));
            float start = Time.realtimeSinceStartup;
            while (!m_Done && Time.realtimeSinceStartup - start < timeout)
                yield return null;
            if (!m_Done)
            {
                Fail("timeout", $"scenario did not finish in {timeout}s");
                StopCoroutine(routine);
            }
            Log(m_Failures == 0 ? "ALL PASS" : $"FAILURES: {m_Failures}");
            yield return new WaitForSecondsRealtime(0.5f);
            Quit();
        }

        bool m_Done;

        IEnumerator Guard(IEnumerator inner)
        {
            while (true)
            {
                object current;
                try
                {
                    if (!inner.MoveNext())
                        break;
                    current = inner.Current;
                }
                catch (Exception e)
                {
                    Fail("exception", e.ToString());
                    break;
                }
                yield return current;
            }
            yield return FinishTogether();
            m_Done = true;
        }

        int m_SyncStep;

        /// <summary>두 PC가 모두 이 지점에 올 때까지 기다린다.</summary>
        protected IEnumerator Sync(string name, float timeout = 90f)
        {
            m_SyncStep++;
            var mine = PlayerController.Local.GetComponent<TestSyncState>();
            mine.Step.Value = m_SyncStep;
            int target = m_SyncStep;
            yield return WaitUntil("sync " + name, () =>
            {
                foreach (var player in PlayerController.All)
                {
                    if (player.GetComponent<TestSyncState>().Step.Value < target)
                        return false;
                }
                return true;
            }, timeout);
        }

        /// <summary>
        /// 먼저 끝난 쪽이 바로 종료하면 상대 테스트가 끊기므로, 준비 표시를 내려 "끝났음"을 알리고 상대도 끝날 때까지 기다린다.
        /// </summary>
        IEnumerator FinishTogether()
        {
            var local = PlayerController.Local;
            if (local == null || !local.IsSpawned)
                yield break;
            local.IsReady.Value = false;
            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < 90f)
            {
                bool allDone = true;
                foreach (var player in PlayerController.All)
                    allDone &= !player.IsReady.Value;
                if (allDone || PlayerController.Local == null)
                    break;
                yield return null;
            }
            yield return new WaitForSecondsRealtime(0.5f);
        }

        // ---------------------------------------------------------------- 도우미

        /// <summary>시험 도중 호스트와 동료가 역할을 바꿨는지(새 방을 동료가 만든 경우)</summary>
        static bool s_RolesSwapped;

        static bool IsHost => LaunchArgs.AutoHost != s_RolesSwapped;

        static void Log(string message) => GameLog.Info("[Test] " + message);

        protected void Pass(string name) => Log("PASS " + name);

        protected void Fail(string name, string reason)
        {
            m_Failures++;
            GameLog.Error($"[Test] FAIL {name}: {reason}");
        }

        protected void Check(string name, bool condition, string detail = "")
        {
            if (condition)
                Pass(name + (string.IsNullOrEmpty(detail) ? "" : $" ({detail})"));
            else
                Fail(name, detail);
        }

        protected IEnumerator WaitUntil(string name, Func<bool> condition, float timeout)
        {
            float start = Time.realtimeSinceStartup;
            while (!condition())
            {
                if (Time.realtimeSinceStartup - start > timeout)
                {
                    Fail(name, $"timed out after {timeout}s");
                    yield break;
                }
                yield return null;
            }
            Pass(name);
        }

        /// <summary>
        /// 화면 대신 카메라를 텍스처에 직접 그려 저장한다. PC 화면이 잠겨 창이 그려지지 않아도 스크린샷이 나온다.
        /// 그리는 동안만 화면 UI를 카메라 기준 UI로 바꿔 함께 찍는다.
        /// </summary>
        protected IEnumerator Shot(string name)
        {
            // 그래픽 장치 없이(-nographics) 시험할 때는 그릴 수 없다.
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                yield break;
            // 창 없이(-batchmode) 돌 때는 WaitForEndOfFrame이 돌아오지 않는다.
            if (Application.isBatchMode)
                yield return null;
            else
                yield return new WaitForEndOfFrame();
            string path = Path.Combine(m_ShotDir, $"{(IsHost ? "host" : "client")}_{name}.png");
            var camera = Camera.main;
            if (camera == null)
            {
                ScreenCapture.CaptureScreenshot(path);
                yield break;
            }

            var texture = Capture(camera, 1280);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Destroy(texture);
            Log("Screenshot " + path);
            yield return null;
        }

        /// <summary>카메라 화면을 UI까지 포함해 width 픽셀 너비 그림으로 찍는다(높이는 창 비율을 따른다). 프레임 끝에서 불러야 한다.</summary>
        static Texture2D Capture(Camera camera, int width)
        {
            // 창과 같은 비율로 찍는다(16:10 같은 화면 비율 확인용).
            int height = Application.isBatchMode ? width * 9 / 16
                : Mathf.RoundToInt(width * Screen.height / (float)Mathf.Max(1, Screen.width));
            var canvases = new List<(Canvas canvas, RenderMode mode, string layer, int order)>();
            foreach (var canvas in FindObjectsByType<Canvas>())
            {
                if (!canvas.isRootCanvas || canvas.renderMode != RenderMode.ScreenSpaceOverlay)
                    continue;
                canvases.Add((canvas, canvas.renderMode, canvas.sortingLayerName, canvas.sortingOrder));
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                canvas.sortingLayerName = Layers.SortWorldUI;
                canvas.sortingOrder = 1000;
            }
            Canvas.ForceUpdateCanvases();

            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var previousTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            texture.Apply();
            camera.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            RenderTexture.ReleaseTemporary(target);

            foreach (var (canvas, mode, layer, order) in canvases)
            {
                canvas.renderMode = mode;
                canvas.sortingLayerName = layer;
                canvas.sortingOrder = order;
            }
            return texture;
        }

        protected static IEnumerator Hold(Vector2 move, float seconds)
        {
            var input = PlayerController.Local.Input;
            input.ScriptedMove = move;
            yield return new WaitForSeconds(seconds);
            input.ScriptedMove = Vector2.zero;
        }

        protected static PlayerController Remote()
        {
            foreach (var player in PlayerController.All)
            {
                if (!player.IsOwner)
                    return player;
            }
            return null;
        }

        protected static string Pos(Component c) => c == null ? "none" : $"({c.transform.position.x:F2},{c.transform.position.y:F2})";

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit(0);
#endif
        }

        // ---------------------------------------------------------------- 시나리오

        void RegisterScenarios()
        {
            m_Scenarios["connect"] = ScenarioConnect;
            RegisterStageScenarios();
        }

        partial void RegisterStageScenarios();

        protected void Register(string name, Func<IEnumerator> scenario) => m_Scenarios[name] = scenario;

        /// <summary>두 플레이어가 접속하고 준비해서 게임을 시작할 때까지(여러 시나리오가 공통으로 쓴다).</summary>
        protected IEnumerator SetupGame(bool lobbyShot = false)
        {
            yield return WaitUntil("connected", () => ConnectionManager.Instance.State == ConnectionState.Connected && PlayerController.Local != null, 30f);
            PlayerController.Local.Input.Scripted = true;
            yield return WaitUntil("two players", () => PlayerController.All.Count == 2, 30f);
            Check("player index", PlayerController.Local.PlayerIndex.Value == (IsHost ? 0 : 1),
                $"index={PlayerController.Local.PlayerIndex.Value}");

            yield return new WaitForSeconds(1f);
            if (lobbyShot)
            {
                // 호스트 주소(IP:포트)가 복사 버튼에 가리지 않고 칸 안에 다 들어간다.
                var code = GameObject.Find("UI/Canvas/Lobby/Card/RoomPanel/CodeBox/CodeValue")?.GetComponent<TMPro.TMP_Text>();
                if (code != null)
                {
                    code.ForceMeshUpdate();
                    float shown = code.GetRenderedValues(true).x;
                    Check("room code fits", shown <= code.rectTransform.rect.width + 1f,
                        $"'{code.text}' {shown:F0}px in {code.rectTransform.rect.width:F0}px");
                }
                else
                {
                    Check("room code fits", false, "CodeValue not found");
                }
                yield return Shot("lobby");
            }
            PlayerController.Local.IsReady.Value = true;
            yield return WaitUntil("all ready", GameManager.AreAllPlayersReady, 15f);

            if (IsHost)
            {
                yield return new WaitForSeconds(0.5f);
                GameManager.Instance.RequestStartGameRpc();
            }
            yield return WaitUntil("phase playing", () => GameManager.Instance.CurrentPhase == GamePhase.Playing, 15f);
            yield return new WaitForSeconds(1f);
        }

        /// <summary>목표 지점까지 걸어간다(장애물은 피하지 않으므로 길이 트인 곳에서 쓴다).</summary>
        protected static IEnumerator WalkTo(Vector2 target, float tolerance = 0.15f, float timeout = 8f)
        {
            var player = PlayerController.Local;
            float start = Time.time;
            while (Time.time - start < timeout)
            {
                Vector2 delta = target - (Vector2)player.transform.position;
                if (delta.magnitude <= tolerance)
                    break;
                player.Input.ScriptedMove = delta.magnitude > 0.6f ? delta.normalized : delta / 0.6f;
                yield return null;
            }
            player.Input.ScriptedMove = Vector2.zero;
            yield return new WaitForSeconds(0.1f);
        }

        /// <summary>2단계: 접속 → 준비 → 시작 → 이동 동기화</summary>
        IEnumerator ScenarioConnect()
        {
            yield return SetupGame(lobbyShot: true);

            Vector3 before = PlayerController.Local.transform.position;
            yield return Hold(IsHost ? Vector2.right : Vector2.up, 1.2f);
            yield return new WaitForSeconds(0.6f);
            Vector3 after = PlayerController.Local.transform.position;
            Check("local moved", (after - before).magnitude > 3f, $"moved {(after - before).magnitude:F2}");
            Log($"LocalPos {Pos(PlayerController.Local)} RemotePos {Pos(Remote())}");

            // 상대도 움직이는 시간을 기다린 뒤 서로 본 위치를 로그로 남긴다(두 로그를 비교한다).
            yield return new WaitForSeconds(2.5f);
            Log($"SyncCheck self={Pos(PlayerController.Local)} other={Pos(Remote())}");
            yield return Shot("ingame");
            yield return new WaitForSeconds(1.5f);
        }
    }
}
