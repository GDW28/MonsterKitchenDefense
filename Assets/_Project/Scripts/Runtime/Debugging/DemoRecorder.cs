using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Threading;
using MonsterKitchen.Game;
using MonsterKitchen.Player;
using MonsterKitchen.World;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace MonsterKitchen.Debugging
{
    /// <summary>
    /// 시연 영상용 녹화. 실행 인자 -mkd-record 폴더 로 켠다(-mkd-record-fps, 기본 30).
    /// 게임 화면을 초당 fps장 JPG로 저장하고, 장마다 찍은 시각과 내 요리사가 있는 맵을 frames.txt에 남긴다.
    /// 시각은 PC 전체가 함께 쓰는 시계(Windows의 QueryPerformanceCounter)라서, 같은 PC에서 띄운 두 창의 영상을 나란히 맞출 수 있다.
    /// (C#의 Stopwatch는 Unity에서 프로그램마다 시작 시각을 0으로 잡아 두 창의 시각이 어긋난다.)
    /// 시나리오가 남기는 장면 표시(Beat)는 beats.txt에 남고, 편집은 Tools/DemoVideo/make_demo.py가 한다.
    /// 게임이 끊기지 않도록 화면은 GPU에서 비동기로 읽어 오고, JPG 압축과 저장은 따로 도는 스레드가 한다.
    /// </summary>
    public class DemoRecorder : MonoBehaviour
    {
        public static DemoRecorder Instance { get; private set; }

        const int Quality = 88;

        readonly struct Frame
        {
            public readonly int Index;
            public readonly byte[] Pixels;
            public readonly int Width;
            public readonly int Height;

            public Frame(int index, byte[] pixels, int width, int height)
            {
                Index = index;
                Pixels = pixels;
                Width = width;
                Height = height;
            }
        }

        readonly BlockingCollection<Frame> m_Queue = new(new ConcurrentQueue<Frame>(), 90);
        readonly ConcurrentBag<byte[]> m_Pool = new();
        string m_Dir;
        long m_IntervalTicks;
        long m_NextTick;
        int m_Index;
        int m_Pending;
        int m_Dropped;
        bool m_Recording;
        RenderTexture m_Target;
        StreamWriter m_Frames;
        StreamWriter m_Beats;
        Thread[] m_Workers;
        string m_EncodeError;

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        static extern bool QueryPerformanceCounter(out long value);

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        static extern bool QueryPerformanceFrequency(out long value);

        static long Now() => QueryPerformanceCounter(out long value) ? value : Stopwatch.GetTimestamp();

        static long Frequency() => QueryPerformanceFrequency(out long value) ? value : Stopwatch.Frequency;
#else
        static long Now() => Stopwatch.GetTimestamp();

        static long Frequency() => Stopwatch.Frequency;
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            string dir = LaunchArgs.Get("-mkd-record");
            if (string.IsNullOrEmpty(dir))
                return;
            var go = new GameObject("DemoRecorder");
            DontDestroyOnLoad(go);
            go.AddComponent<DemoRecorder>().Begin(dir, Mathf.Clamp(LaunchArgs.GetInt("-mkd-record-fps", 30), 1, 60));
        }

        void Begin(string dir, int fps)
        {
            Instance = this;
            m_Dir = dir;
            Directory.CreateDirectory(dir);
            m_IntervalTicks = Frequency() / fps;
            m_Frames = new StreamWriter(Path.Combine(dir, "frames.txt"));
            m_Beats = new StreamWriter(Path.Combine(dir, "beats.txt")) { AutoFlush = true };
            File.WriteAllText(Path.Combine(dir, "meta.txt"),
                $"frequency {Frequency()}\nfps {fps}\nuvStartsAtTop {SystemInfo.graphicsUVStartsAtTop}\n" +
                $"role {(LaunchArgs.AutoHost ? "host" : "client")}\nscreen {Screen.width}x{Screen.height}\n");

            m_Workers = new Thread[3];
            for (int i = 0; i < m_Workers.Length; i++)
            {
                m_Workers[i] = new Thread(Encode) { IsBackground = true, Name = "DemoRecorder" + i };
                m_Workers[i].Start();
            }
            m_Recording = true;
            StartCoroutine(Loop());
            GameLog.Info($"[Demo] Recording to {dir} at {fps} fps");
        }

        /// <summary>편집에서 쓸 장면 표시를 남긴다(녹화 중이 아니면 아무것도 하지 않는다).</summary>
        public static void Beat(string name)
        {
            if (Instance == null || !Instance.m_Recording)
                return;
            Instance.m_Beats.WriteLine($"{Now()} {name}");
            GameLog.Info("[Demo] Beat " + name);
        }

        IEnumerator Loop()
        {
            var endOfFrame = new WaitForEndOfFrame();
            m_NextTick = Now();
            while (m_Recording)
            {
                yield return endOfFrame;
                if (!m_Recording)
                    break;
                long now = Now();
                if (now < m_NextTick)
                    continue;
                // 늦었으면 밀린 칸은 건너뛰고 지금부터 다시 맞춘다(시각은 실제로 찍은 때를 남기므로 편집에서 맞춰진다).
                m_NextTick += m_IntervalTicks;
                if (now - m_NextTick > m_IntervalTicks)
                    m_NextTick = now + m_IntervalTicks;
                CaptureFrame(now);
            }
        }

        void CaptureFrame(long ticks)
        {
            int width = Screen.width;
            int height = Screen.height;
            if (m_Target == null || m_Target.width != width || m_Target.height != height)
            {
                // 이미 요청한 읽기는 요청할 때의 내용을 복사해 가므로 새로 만들어도 된다.
                m_Target = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32);
                m_Target.Create();
            }
            ScreenCapture.CaptureScreenshotIntoRenderTexture(m_Target);
            int index = m_Index++;
            m_Frames.WriteLine($"{index} {ticks} {MapCode()} {PhaseCode()}");
            Interlocked.Increment(ref m_Pending);
            AsyncGPUReadback.Request(m_Target, 0, TextureFormat.RGBA32, request => OnReadback(request, index, width, height));
        }

        void OnReadback(AsyncGPUReadbackRequest request, int index, int width, int height)
        {
            try
            {
                if (request.hasError)
                {
                    m_Dropped++;
                    return;
                }
                NativeArray<byte> data = request.GetData<byte>();
                if (!m_Pool.TryTake(out var pixels) || pixels.Length != data.Length)
                    pixels = new byte[data.Length];
                data.CopyTo(pixels);
                if (!m_Queue.TryAdd(new Frame(index, pixels, width, height)))
                {
                    m_Dropped++;
                    m_Pool.Add(pixels);
                }
            }
            finally
            {
                Interlocked.Decrement(ref m_Pending);
            }
        }

        void Encode()
        {
            foreach (var frame in m_Queue.GetConsumingEnumerable())
            {
                try
                {
                    byte[] jpg = ImageConversion.EncodeArrayToJPG(frame.Pixels, GraphicsFormat.R8G8B8A8_UNorm,
                        (uint)frame.Width, (uint)frame.Height, 0, Quality);
                    File.WriteAllBytes(Path.Combine(m_Dir, $"{frame.Index:D6}.jpg"), jpg);
                }
                catch (Exception e)
                {
                    m_EncodeError ??= e.GetType().Name + ": " + e.Message;
                }
                m_Pool.Add(frame.Pixels);
            }
        }

        /// <summary>녹화를 멈추고 아직 저장하지 못한 사진을 다 저장할 때까지 기다린다(시나리오 끝에서 부른다).</summary>
        public IEnumerator Finish()
        {
            if (!m_Recording)
                yield break;
            m_Recording = false;
            float start = Time.realtimeSinceStartup;
            while (Volatile.Read(ref m_Pending) > 0 && Time.realtimeSinceStartup - start < 10f)
                yield return null;
            m_Queue.CompleteAdding();
            while (Array.Exists(m_Workers, w => w.IsAlive) && Time.realtimeSinceStartup - start < 120f)
                yield return null;
            CloseFiles();
            GameLog.Info($"[Demo] Recorded {m_Index} frames, dropped {m_Dropped}" +
                (m_EncodeError != null ? $", encode error: {m_EncodeError}" : ""));
        }

        void OnApplicationQuit()
        {
            if (!m_Recording)
                return;
            m_Recording = false;
            m_Queue.CompleteAdding();
            foreach (var worker in m_Workers)
                worker.Join(5000);
            CloseFiles();
        }

        void CloseFiles()
        {
            m_Frames?.Dispose();
            m_Frames = null;
            m_Beats?.Dispose();
            m_Beats = null;
        }

        static string MapCode()
        {
            var local = PlayerController.Local;
            if (local == null || !local.IsSpawned)
                return "-";
            var travel = local.GetComponent<PlayerTravel>();
            if (travel == null)
                return "-";
            if (travel.IsBusy)
                return "T";
            return travel.CurrentMap.Value == MapId.Kitchen ? "K" : "D";
        }

        static string PhaseCode() => GameManager.Instance == null ? "-" : GameManager.Instance.CurrentPhase.ToString();
    }
}
