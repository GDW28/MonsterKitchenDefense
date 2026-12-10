using System;

namespace MonsterKitchen
{
    /// <summary>
    /// 실행 인자를 읽는다. 한 PC에서 두 창을 띄워 테스트할 때 사용한다.
    /// 예) Game.exe -mkd-host            : 직접 연결 호스트로 바로 시작
    ///     Game.exe -mkd-client 127.0.0.1 : 해당 IP의 호스트에 바로 접속
    ///     -mkd-port 7777, -mkd-autotest 시나리오이름, -mkd-profile 이름
    ///     -mkd-relay 파일               : 참가 코드(Relay)로 시험. 호스트(-mkd-host)는 코드를 파일에 적고, 참가자는 파일에서 읽는다
    ///     -mkd-offline                  : Unity Cloud(참가 코드·음성)에 접속하지 않고 실행
    /// </summary>
    public static class LaunchArgs
    {
        static string[] s_Args;

        static string[] Args => s_Args ??= Environment.GetCommandLineArgs();

        public static bool Has(string name)
        {
            foreach (var arg in Args)
            {
                if (string.Equals(arg, name, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public static string Get(string name, string fallback = null)
        {
            var args = Args;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase) && !args[i + 1].StartsWith("-"))
                    return args[i + 1];
            }
            return fallback;
        }

        public static int GetInt(string name, int fallback)
        {
            return int.TryParse(Get(name), out int value) ? value : fallback;
        }

        public static bool AutoHost => Has("-mkd-host");
        public static string AutoClientAddress => Get("-mkd-client");
        /// <summary>직접 연결에 쓰는 기본 포트. 이 포트일 때는 주소에 포트 번호를 적지 않아도 된다.</summary>
        public const ushort DefaultPort = 7777;
        public static ushort Port => (ushort)GetInt("-mkd-port", DefaultPort);
        public static string AutoTestScenario => Get("-mkd-autotest");
        /// <summary>참가 코드(Relay) 접속을 자동으로 시험할 때 코드를 주고받는 파일</summary>
        public static string RelayCodeFile => Get("-mkd-relay");
        /// <summary>Unity Cloud에 접속하지 않는다(인터넷이 필요 없는 시험용)</summary>
        public static bool Offline => Has("-mkd-offline");
        public static string Profile => Get("-mkd-profile");
    }
}
