using System;
using System.Collections.Generic;
using MonsterKitchen.Data;
using MonsterKitchen.Game;
using MonsterKitchen.Player;
using MonsterKitchen.UI;
using MonsterKitchen.World;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace MonsterKitchen.Defense
{
    /// <summary>
    /// 길 옆의 정해진 배치 칸. 비어 있으면 음식 1개로 기본형을 소환하고(레벨 1), 같은 속성 음식으로 레벨 5까지 강화한다.
    /// 레벨 3이 기획서의 "진화"(음식 2개)다. 소환/강화/회수 요청은 호스트가 확인하고 처리한다.
    /// </summary>
    public class PlacementSlot : NetworkBehaviour
    {
        public static readonly List<PlacementSlot> All = new();

        public static event Action<PlacementSlot> AnyChanged;

        [SerializeField] int index;

        public readonly NetworkVariable<Element> ElementType = new();
        public readonly NetworkVariable<AllyTier> Tier = new(AllyTier.None);
        /// <summary>0 = 빈 칸, 1~5 = 몬스터 레벨</summary>
        public readonly NetworkVariable<byte> Level = new();

        AllyMonster m_Ally;

        public int Index => index;
        public bool IsEmpty => Level.Value == 0;
        public bool IsMaxLevel => Level.Value >= GameBalance.MaxLevel;
        public AllyDefinition CurrentAlly => IsEmpty || GameDatabase.Current == null ? null : GameDatabase.Current.Ally(ElementType.Value, Tier.Value);
        /// <summary>지금 레벨이 반영된 사거리</summary>
        public float CurrentRange => CurrentAlly != null ? CurrentAlly.range * GameDatabase.Current.balance.RangeAt(Level.Value) : 0f;
        public AllyMonster Ally => m_Ally;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public override void OnNetworkSpawn()
        {
            ElementType.OnValueChanged += OnElementChanged;
            Level.OnValueChanged += OnLevelChanged;
        }

        public override void OnNetworkDespawn()
        {
            ElementType.OnValueChanged -= OnElementChanged;
            Level.OnValueChanged -= OnLevelChanged;
        }

        void OnElementChanged(Element previous, Element current) => AnyChanged?.Invoke(this);
        void OnLevelChanged(byte previous, byte current) => AnyChanged?.Invoke(this);

        // ---------------------------------------------------------------- 요청(누구나) → 호스트에서 처리

        [Rpc(SendTo.Server)]
        public void RequestSummonRpc(Element element, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            string problem = ValidateRequester(sender);
            if (problem == null && !IsEmpty)
                problem = "이미 몬스터가 있는 칸이에요.";
            var balance = GameDatabase.Current.balance;
            if (problem == null && !TeamResources.Instance.ServerTrySpend(element, balance.SummonCost))
                problem = $"{ElementChart.Name(element)} 음식이 부족해요! 주방에서 요리해 주세요.";
            if (problem != null)
            {
                RejectRpc(problem, RpcTarget.Single(sender, RpcTargetUse.Temp));
                return;
            }

            m_Ally = DefenseDirector.Instance.ServerSpawnAlly(element, this);
            ElementType.Value = element;
            SetLevel(1);
            MatchStats.Instance.ServerAddSummon(PlayerIndexOf(sender));
        }

        /// <summary>한 단계 강화(레벨 3이 되면 진화)</summary>
        [Rpc(SendTo.Server)]
        public void RequestUpgradeRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            string problem = ValidateRequester(sender);
            if (problem == null && IsEmpty)
                problem = "먼저 몬스터를 소환해 주세요.";
            if (problem == null && IsMaxLevel)
                problem = "이미 최고 레벨이에요.";
            var balance = GameDatabase.Current.balance;
            var element = ElementType.Value;
            int next = Level.Value + 1;
            int cost = balance.CostToReach(next);
            if (problem == null && !TeamResources.Instance.ServerTrySpend(element, cost))
                problem = $"강화하려면 {ElementChart.Name(element)} 음식 {cost}개가 필요해요.";
            if (problem != null)
            {
                RejectRpc(problem, RpcTarget.Single(sender, RpcTargetUse.Temp));
                return;
            }

            if (m_Ally != null)
                m_Ally.ServerSetLevel(next);
            SetLevel(next);
            MatchStats.Instance.ServerAddEvolve(PlayerIndexOf(sender));
        }

        /// <summary>
        /// 회수: 몬스터를 돌려보내 칸을 비운다(음식은 돌려받지 못한다). 다음 웨이브 속성에 맞춰 다시 소환할 때 쓴다.
        /// </summary>
        [Rpc(SendTo.Server)]
        public void RequestRecallRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            string problem = ValidateRequester(sender);
            if (problem == null && IsEmpty)
                problem = "회수할 몬스터가 없어요.";
            if (problem != null)
            {
                RejectRpc(problem, RpcTarget.Single(sender, RpcTargetUse.Temp));
                return;
            }
            ServerClear();
        }

        void SetLevel(int level)
        {
            Level.Value = (byte)level;
            Tier.Value = GameBalance.TierOf(level);
        }

        /// <summary>요청한 플레이어가 방어 맵에 있고 게임 중인지 확인한다. 문제가 있으면 이유를 돌려준다.</summary>
        public static string ValidateRequester(ulong clientId)
        {
            var game = GameManager.Instance;
            if (game == null || game.CurrentPhase != GamePhase.Playing)
                return "지금은 할 수 없어요.";
            var player = PlayerController.FindByClient(clientId);
            if (player == null)
                return "플레이어를 찾을 수 없어요.";
            var travel = player.GetComponent<PlayerTravel>();
            if (travel.IsTraveling.Value || travel.CurrentMap.Value != MapId.Defense)
                return "방어 맵에 있어야 할 수 있어요.";
            return null;
        }

        static int PlayerIndexOf(ulong clientId)
        {
            var player = PlayerController.FindByClient(clientId);
            return player != null ? player.PlayerIndex.Value : 0;
        }

        [Rpc(SendTo.SpecifiedInParams)]
        void RejectRpc(FixedString128Bytes message, RpcParams rpcParams)
        {
            ToastPanel.PostError(message.ToString());
        }

        /// <summary>호스트가 게임을 정리할 때 칸을 비운다.</summary>
        public void ServerClear()
        {
            if (m_Ally != null && m_Ally.IsSpawned)
                m_Ally.NetworkObject.Despawn();
            m_Ally = null;
            SetLevel(0);
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.9f, 0.4f);
            Gizmos.DrawWireSphere(transform.position, 0.55f);
        }
    }
}
