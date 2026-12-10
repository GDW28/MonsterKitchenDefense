using System;
using UnityEngine;
using UnityEngine.UI;

namespace MonsterKitchen.UI
{
    /// <summary>타이틀 화면: 게임 제목, 시작하기, 게임 방법, 설정, 종료</summary>
    public class TitleScreen : MonoBehaviour
    {
        [SerializeField] Button startButton;
        [SerializeField] Button helpButton;
        [SerializeField] Button settingsButton;
        [SerializeField] Button quitButton;
        [Tooltip("설정·게임 방법 창이 열려 있는 동안 숨길 것(제목, 메뉴)")]
        [SerializeField] GameObject[] coverable = new GameObject[0];

        public event Action StartRequested;
        public event Action HelpRequested;
        public event Action SettingsRequested;

        void Awake()
        {
            startButton.onClick.AddListener(() => StartRequested?.Invoke());
            if (helpButton != null)
                helpButton.onClick.AddListener(() => HelpRequested?.Invoke());
            if (settingsButton != null)
                settingsButton.onClick.AddListener(() => SettingsRequested?.Invoke());
            quitButton.onClick.AddListener(Quit);
        }

        /// <summary>
        /// 설정·게임 방법 창이 열려 있으면 제목과 메뉴를 숨긴다.
        /// (창보다 넓은 큰 제목 글자가 창 양옆으로 반쯤 삐져나와 보이지 않게)
        /// </summary>
        public void SetCovered(bool covered)
        {
            foreach (var part in coverable)
            {
                if (part != null && part.activeSelf == covered)
                    part.SetActive(!covered);
            }
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
