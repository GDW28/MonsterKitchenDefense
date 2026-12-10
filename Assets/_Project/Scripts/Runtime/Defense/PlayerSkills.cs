using System;
using MonsterKitchen.Data;
using MonsterKitchen.Game;
using MonsterKitchen.Player;
using MonsterKitchen.UI;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace MonsterKitchen.Defense
{
    public enum SkillKind : byte
    {
        /// <summary>Q 응원하기: 선택한 몬스터 공격력 증가</summary>
        Focus,
        /// <summary>E 다 같이 힘내!: 내 주변 몬스터 공격 속도 증가</summary>
        Rally,
    }

    /// <summary>
    /// 방어 맵에 있는 요리사만 쓸 수 있는 스킬. 러시 때 둘 다 주방에 가면 쓸 수 없으므로 "누가 어디 있을지"가 더 중요해진다.
    /// 판정과 재사용 시간은 호스트가 관리한다.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public class PlayerSkills : NetworkBehaviour
    {
        /// <summary>다시 쓸 수 있게 되는 서버 시각</summary>
        public readonly NetworkVariable<double> FocusReadyAt = new();
        public readonly NetworkVariable<double> RallyReadyAt = new();

        /// <summary>(누가, 무슨 스킬, 효과 위치) — 모든 PC에서 연출/효과음에 쓴다.</summary>
        public static event Action<PlayerSkills, SkillKind, Vector3> SkillUsed;

        PlayerController m_Player;

        public PlayerController Player => m_Player;
        static GameBalance Balance => GameDatabase.Current.balance;

        void Awake()
        {
            m_Player = GetComponent<PlayerController>();
        }

        public double ServerNow => IsSpawned ? NetworkManager.ServerTime.Time : 0;

        public float SecondsUntilReady(SkillKind kind)
        {
            if (!IsSpawned)
                return 0f;
            double readyAt = kind == SkillKind.Focus ? FocusReadyAt.Value : RallyReadyAt.Value;
            return Mathf.Max(0f, (float)(readyAt - NetworkManager.ServerTime.Time));
        }

        public float Cooldown(SkillKind kind) => kind == SkillKind.Focus ? Balance.focusCooldown : Balance.rallyCooldown;

        // ---------------------------------------------------------------- 내 PC 입력

        void Update()
        {
            if (!IsSpawned || !IsOwner || !DefenseController.LocalPlayerInDefense)
                return;
            if (m_Player.Input.Skill1Pressed)
                TryUse(SkillKind.Focus);
            if (m_Player.Input.Skill2Pressed)
                TryUse(SkillKind.Rally);
        }

        /// <summary>스킬 버튼이나 단축키를 눌렀을 때(내 PC). 할 수 없으면 이유를 띄운다.</summary>
        public void TryUse(SkillKind kind)
        {
            if (!IsOwner)
                return;
            var game = GameManager.Instance;
            if (game == null || game.CurrentPhase != GamePhase.Playing)
                return;
            if (!DefenseController.LocalPlayerInDefense)
            {
                ToastPanel.PostError("스킬은 방어 맵에서만 쓸 수 있어요.");
                return;
            }
            float wait = SecondsUntilReady(kind);
            if (wait > 0.05f)
            {
                ToastPanel.PostError($"{Mathf.CeilToInt(wait)}초 뒤에 다시 쓸 수 있어요.");
                return;
            }
            if (kind == SkillKind.Focus)
            {
                var slot = DefenseController.Selected;
                if (slot == null || slot.IsEmpty)
                {
                    ToastPanel.PostError("응원할 몬스터가 있는 칸을 먼저 클릭해 주세요.");
                    return;
                }
                FocusRpc(slot.Index);
            }
            else
            {
                RallyRpc();
            }
        }

        // ---------------------------------------------------------------- 호스트

        [Rpc(SendTo.Owner)]
        void RejectRpc(FixedString128Bytes message) => ToastPanel.PostError(message.ToString());

        bool ServerReady(double readyAt, out string problem)
        {
            problem = PlacementSlot.ValidateRequester(OwnerClientId);
            if (problem == null && NetworkManager.ServerTime.Time < readyAt - 0.1)
                problem = "아직 다시 쓸 수 없어요.";
            return problem == null;
        }

        [Rpc(SendTo.Server)]
        void FocusRpc(int slotIndex)
        {
            if (!ServerReady(FocusReadyAt.Value, out string problem))
            {
                RejectRpc(problem);
                return;
            }
            var slot = PlacementSlot.All.Find(s => s.Index == slotIndex);
            if (slot == null || slot.IsEmpty || slot.Ally == null)
            {
                RejectRpc("응원할 몬스터가 없어요.");
                return;
            }
            slot.Ally.ServerApplyFocus(Balance.focusSeconds);
            FocusReadyAt.Value = NetworkManager.ServerTime.Time + Balance.focusCooldown;
            SkillUsedRpc(SkillKind.Focus, slot.Ally.transform.position);
        }

        [Rpc(SendTo.Server)]
        void RallyRpc()
        {
            if (!ServerReady(RallyReadyAt.Value, out string problem))
            {
                RejectRpc(problem);
                return;
            }
            Vector2 center = transform.position;
            float radiusSq = Balance.rallyRadius * Balance.rallyRadius;
            int count = 0;
            foreach (var ally in AllyMonster.Active)
            {
                if (((Vector2)ally.transform.position - center).sqrMagnitude <= radiusSq)
                {
                    ally.ServerApplyRally(Balance.rallySeconds);
                    count++;
                }
            }
            if (count == 0)
            {
                RejectRpc("주변에 몬스터가 없어요. 몬스터 가까이 가서 써 주세요.");
                return;
            }
            RallyReadyAt.Value = NetworkManager.ServerTime.Time + Balance.rallyCooldown;
            SkillUsedRpc(SkillKind.Rally, transform.position);
        }

        /// <summary>게임을 새로 시작할 때 재사용 시간을 초기화한다.</summary>
        public void ServerResetCooldowns()
        {
            FocusReadyAt.Value = 0;
            RallyReadyAt.Value = 0;
        }

        [Rpc(SendTo.ClientsAndHost)]
        void SkillUsedRpc(SkillKind kind, Vector3 position)
        {
            var color = Palette.PlayerColor(m_Player.PlayerIndex.Value);
            if (kind == SkillKind.Focus)
            {
                Effects.FxSystem.Burst(position + Vector3.up * 0.6f, Palette.Hex("FF8A5A"), 1.3f);
                Effects.FxSystem.Text(position + Vector3.up * 1.6f, "응원! 공격력 2배", Palette.Hex("FFB347"), 3.2f, 1.1f);
            }
            else
            {
                Effects.FxSystem.Ring(transform.position + Vector3.up * 0.2f, Palette.Hex("FFD166"), Balance.rallyRadius);
                Effects.FxSystem.Text(transform.position + Vector3.up * 2.1f, "다 같이 힘내!", color, 3.4f, 1.1f);
            }
            SkillUsed?.Invoke(this, kind, position);
        }
    }
}
