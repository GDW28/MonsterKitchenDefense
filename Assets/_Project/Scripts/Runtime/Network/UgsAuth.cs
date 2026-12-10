using System;
using System.Linq;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using UnityEngine;

namespace MonsterKitchen.Network
{
    /// <summary>
    /// Unity Gaming Services 초기화와 익명 로그인. Relay/Lobby(접속)와 Vivox(채팅·음성)가 함께 쓴다.
    /// </summary>
    public static class UgsAuth
    {
        static Task s_SignIn;

        /// <summary>이 프로젝트가 Unity Cloud 프로젝트에 연결되어 있는지(Edit > Project Settings > Services)</summary>
        public static bool IsProjectLinked => !LaunchArgs.Offline && !string.IsNullOrEmpty(Application.cloudProjectId);

        public static bool IsSignedIn => UnityServices.State == ServicesInitializationState.Initialized
            && AuthenticationService.Instance.IsSignedIn;

        public static Task EnsureSignedInAsync()
        {
            if (IsSignedIn)
                return Task.CompletedTask;
            if (s_SignIn == null || s_SignIn.IsFaulted || s_SignIn.IsCanceled)
                s_SignIn = SignInAsync();
            return s_SignIn;
        }

        static async Task SignInAsync()
        {
            if (!IsProjectLinked)
                throw new InvalidOperationException("이 프로젝트가 Unity Cloud 프로젝트에 연결되어 있지 않습니다. (Edit > Project Settings > Services)");

            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                var options = new InitializationOptions();
                options.SetProfile(GetProfile());
                await UnityServices.InitializeAsync(options);
            }
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        /// <summary>
        /// 같은 PC에서 두 인스턴스를 실행해도 서로 다른 익명 계정으로 로그인하도록 프로필을 나눈다.
        /// </summary>
        static string GetProfile()
        {
            string profile = LaunchArgs.Profile;
            if (string.IsNullOrEmpty(profile))
            {
#if UNITY_EDITOR
                // Multiplayer Play Mode 가상 플레이어는 프로젝트 경로가 서로 다르다.
                profile = "ed" + (uint)Application.dataPath.GetHashCode();
#else
                profile = "pl" + Guid.NewGuid().ToString("N").Substring(0, 12);
#endif
            }
            var cleaned = new string(profile.Where(c => char.IsLetterOrDigit(c) || c == '-' || c == '_').ToArray());
            return cleaned.Length > 30 ? cleaned.Substring(0, 30) : cleaned;
        }
    }
}
