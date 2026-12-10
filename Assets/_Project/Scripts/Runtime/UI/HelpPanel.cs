using UnityEngine;
using UnityEngine.UI;

namespace MonsterKitchen.UI
{
    /// <summary>게임 방법(요리 → 납품 → 소환 → 방어, 조작 키). 타이틀과 게임 메뉴에서 연다.</summary>
    public class HelpPanel : MonoBehaviour
    {
        [SerializeField] Button closeButton;

        void Awake() => closeButton.onClick.AddListener(() => gameObject.SetActive(false));

        void Update()
        {
            if (EscapeKey.TryConsume())
                gameObject.SetActive(false);
        }
    }
}
