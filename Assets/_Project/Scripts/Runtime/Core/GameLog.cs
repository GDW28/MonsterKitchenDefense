using UnityEngine;

namespace MonsterKitchen
{
    /// <summary>
    /// 게임 로그를 한 곳에서 남긴다. 빌드 로그에서 "[MKD]"로 검색하면 게임 로그만 볼 수 있다.
    /// </summary>
    public static class GameLog
    {
        const string Prefix = "[MKD] ";

        public static void Info(string message) => Debug.Log(Prefix + message);
        public static void Warn(string message) => Debug.LogWarning(Prefix + message);
        public static void Error(string message) => Debug.LogError(Prefix + message);
    }
}
