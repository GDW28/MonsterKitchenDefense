using Unity.Netcode;

namespace MonsterKitchen.Debugging
{
    /// <summary>
    /// 자동 테스트에서 두 PC가 같은 단계에 도착했는지 맞추는 값(플레이어마다 하나). 게임 진행에는 쓰지 않는다.
    /// </summary>
    public class TestSyncState : NetworkBehaviour
    {
        public readonly NetworkVariable<int> Step = new(0,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
    }
}
