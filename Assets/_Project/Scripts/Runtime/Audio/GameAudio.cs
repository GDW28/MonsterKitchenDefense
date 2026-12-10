using System.Collections.Generic;
using MonsterKitchen.Chat;
using MonsterKitchen.Data;
using MonsterKitchen.Defense;
using MonsterKitchen.Game;
using MonsterKitchen.Kitchen;
using MonsterKitchen.Network;
using MonsterKitchen.Player;
using MonsterKitchen.UI;
using UnityEngine;

namespace MonsterKitchen.Audio
{
    /// <summary>
    /// 게임에서 일어나는 일(이벤트)을 듣고 알맞은 소리를 낸다. 게임 코드에는 소리 코드를 넣지 않고 여기에 모았다.
    /// </summary>
    public class GameAudio : MonoBehaviour
    {
        class StationSound
        {
            public ItemType Item;
            public float Progress;
            public float NextTick;
        }

        readonly Dictionary<KitchenStation, StationSound> m_Stations = new();
        float m_GameOverAt = -1f;

        void OnEnable()
        {
            UIButtonFeedback.Clicked += OnClick;
            PlayerCarry.HeldChanged += OnHeldChanged;
            KitchenStation.Delivered += OnDelivered;
            PlayerTravel.TravelStarted += OnTravel;
            AllyVisual.Fired += OnFired;
            AllyVisual.Impacted += OnImpact;
            AllyVisual.Appeared += OnAllyAppeared;
            AllyVisual.EvolvedVisual += OnAllyEvolved;
            AllyVisual.UpgradedVisual += OnAllyUpgraded;
            PlayerSkills.SkillUsed += OnSkill;
            Enemy.AnyFinished += OnEnemyFinished;
            Enemy.AnySpawned += OnEnemySpawned;
            TeamResources.RestaurantHpChanged += OnRestaurantHp;
            WaveManager.Announced += OnAnnounced;
            GameManager.GameEnded += OnGameEnded;
            ChatManager.LineAdded += OnChat;
            ToastPanel.ErrorShown += OnError;
            if (ConnectionManager.Instance != null)
                ConnectionManager.Instance.Notice += OnNotice;
        }

        void Start()
        {
            if (ConnectionManager.Instance != null)
            {
                ConnectionManager.Instance.Notice -= OnNotice;
                ConnectionManager.Instance.Notice += OnNotice;
            }
        }

        void OnDisable()
        {
            UIButtonFeedback.Clicked -= OnClick;
            PlayerCarry.HeldChanged -= OnHeldChanged;
            KitchenStation.Delivered -= OnDelivered;
            PlayerTravel.TravelStarted -= OnTravel;
            AllyVisual.Fired -= OnFired;
            AllyVisual.Impacted -= OnImpact;
            AllyVisual.Appeared -= OnAllyAppeared;
            AllyVisual.EvolvedVisual -= OnAllyEvolved;
            AllyVisual.UpgradedVisual -= OnAllyUpgraded;
            PlayerSkills.SkillUsed -= OnSkill;
            Enemy.AnyFinished -= OnEnemyFinished;
            Enemy.AnySpawned -= OnEnemySpawned;
            TeamResources.RestaurantHpChanged -= OnRestaurantHp;
            WaveManager.Announced -= OnAnnounced;
            GameManager.GameEnded -= OnGameEnded;
            ChatManager.LineAdded -= OnChat;
            ToastPanel.ErrorShown -= OnError;
            if (ConnectionManager.Instance != null)
                ConnectionManager.Instance.Notice -= OnNotice;
        }

        // ---------------------------------------------------------------- 이벤트 → 소리

        static void OnClick() => AudioManager.Play(SoundId.UiClick);

        static void OnHeldChanged(PlayerCarry carry, ItemType held)
        {
            if (!carry.IsOwner)
                return;
            var target = PlayerCarry.LocalTarget;
            if (held != ItemType.None)
                AudioManager.Play(SoundId.Pickup);
            else if (target != null && target.Type == StationType.Trash)
                AudioManager.Play(SoundId.Trash);
            else if (target == null || target.Type != StationType.Delivery)
                AudioManager.Play(SoundId.Place);
        }

        static void OnDelivered(KitchenStation station, ItemType dish, int reward)
            => AudioManager.PlayAt(reward > 1 ? SoundId.DeliverRush : SoundId.Deliver, station.transform.position);

        static void OnTravel(PlayerTravel travel)
        {
            if (travel.IsOwner)
                AudioManager.Play(SoundId.Portal);
            else
                AudioManager.PlayAt(SoundId.Portal, travel.transform.position, 0.5f);
        }

        static void OnFired(AllyDefinition ally, Vector3 from)
        {
            var id = ally.element switch
            {
                Element.Fire => SoundId.ShootFire,
                Element.Water => SoundId.ShootWater,
                _ => SoundId.ShootLeaf,
            };
            AudioManager.PlayAt(id, from, 0.55f);
        }

        static void OnImpact(AllyDefinition ally, Vector3 point, float multiplier)
        {
            if (ally.style == AttackStyle.Splash)
                AudioManager.PlayAt(ally.element == Element.Fire ? SoundId.Explosion : SoundId.Slow, point, 0.7f);
            else if (ally.rootSeconds > 0f)
                AudioManager.PlayAt(SoundId.Root, point, 0.7f);
            AudioManager.PlayAt(multiplier > 1f ? SoundId.HitStrong : SoundId.Hit, point, multiplier < 1f ? 0.35f : 0.6f);
        }

        static void OnAllyAppeared(AllyMonster ally) => AudioManager.PlayAt(SoundId.Summon, ally.transform.position);
        static void OnAllyEvolved(AllyMonster ally) => AudioManager.PlayAt(SoundId.Evolve, ally.transform.position);
        static void OnAllyUpgraded(AllyMonster ally) => AudioManager.PlayAt(SoundId.Summon, ally.transform.position, 0.8f);
        static void OnSkill(PlayerSkills who, SkillKind kind, Vector3 position)
            => AudioManager.PlayAt(kind == SkillKind.Focus ? SoundId.SkillFocus : SoundId.SkillRally, position);

        static void OnEnemyFinished(Enemy enemy, Enemy.Fate fate)
        {
            if (fate == Enemy.Fate.Defeated)
                AudioManager.PlayAt(SoundId.EnemyDie, enemy.transform.position, 0.6f);
        }

        static void OnEnemySpawned(Enemy enemy)
        {
            if (enemy.Kind.Value == EnemyKind.Boss)
                AudioManager.Play(SoundId.BossRoar);
        }

        static void OnRestaurantHp(int previous, int current)
        {
            if (current < previous)
                AudioManager.Play(SoundId.RestaurantHit, DefenseController.LocalPlayerInDefense ? 1f : 0.55f);
        }

        static void OnAnnounced(Announcement type, int wave)
        {
            switch (type)
            {
                case Announcement.WaveStart: AudioManager.Play(SoundId.WaveStart, 0.7f); break;
                case Announcement.RushWarning:
                case Announcement.RushStart: AudioManager.Play(SoundId.RushAlarm, 0.55f); break;
                case Announcement.BossStart: AudioManager.Play(SoundId.WaveStart); break;
                case Announcement.WaveCleared: AudioManager.Play(SoundId.WaveClear, 0.8f); break;
            }
        }

        void OnGameEnded(bool victory)
        {
            AudioManager.SetMusic(MusicId.None);
            AudioManager.Play(victory ? SoundId.Victory : SoundId.Defeat);
            m_GameOverAt = Time.unscaledTime;
        }

        static void OnChat(ChatLine line)
        {
            var local = PlayerController.Local;
            if (line.PlayerIndex >= 0 && (local == null || line.PlayerIndex != local.PlayerIndex.Value))
                AudioManager.Play(SoundId.Chat);
        }

        static void OnError() => AudioManager.Play(SoundId.Error, 0.6f);

        static void OnNotice(string message)
        {
            if (message.Contains("참가했"))
                AudioManager.Play(SoundId.Join);
        }

        // ---------------------------------------------------------------- 주방 시설 상태 소리(손질, 지글지글, 완성, 탐)

        void Update()
        {
            UpdateMusic();
            UpdateStations();
        }

        void UpdateMusic()
        {
            var connection = ConnectionManager.Instance;
            var game = GameManager.Instance;
            var phase = game != null && game.IsSpawned ? game.CurrentPhase : GamePhase.Lobby;
            bool online = connection != null && connection.State == ConnectionState.Connected;

            if (online && phase == GamePhase.GameOver)
            {
                // 결과 음악이 끝나면 다시 메뉴 음악
                if (m_GameOverAt > 0f && Time.unscaledTime - m_GameOverAt > 4f)
                    AudioManager.SetMusic(MusicId.Menu);
                return;
            }
            m_GameOverAt = -1f;
            if (online && phase == GamePhase.Playing)
                AudioManager.SetMusic(KitchenRules.RushActive ? MusicId.Rush : MusicId.Game);
            else
                AudioManager.SetMusic(MusicId.Menu);
        }

        void UpdateStations()
        {
            float now = Time.time;
            foreach (var station in KitchenStation.All)
            {
                if (!station.IsSpawned)
                    continue;
                if (!m_Stations.TryGetValue(station, out var sound))
                {
                    sound = new StationSound { Item = station.Item.Value, Progress = station.Progress.Value };
                    m_Stations[station] = sound;
                    continue;
                }

                var item = station.Item.Value;
                float progress = station.Progress.Value;
                var position = station.transform.position;

                if (item != sound.Item)
                {
                    if (station.Type == StationType.Board && ItemInfo.IsChopped(item) && ItemInfo.IsRaw(sound.Item))
                        AudioManager.PlayAt(SoundId.ChopDone, position);
                    else if (station.IsCooker && ItemInfo.IsDish(item))
                        AudioManager.PlayAt(SoundId.CookDone, position);
                    else if (station.IsCooker && item == ItemType.Burnt)
                        AudioManager.PlayAt(SoundId.Burnt, position);
                }
                else if (now >= sound.NextTick)
                {
                    if (station.Type == StationType.Board && ItemInfo.IsRaw(item) && progress > sound.Progress + 0.001f)
                    {
                        AudioManager.PlayAt(SoundId.Chop, position, 0.8f);
                        sound.NextTick = now + 0.22f;
                    }
                    else if (station.IsCooking)
                    {
                        AudioManager.PlayAt(station.Type == StationType.Grill ? SoundId.Sizzle : SoundId.Bubble, position, 0.35f);
                        sound.NextTick = now + 0.55f;
                    }
                    else if (station.IsOvercooking && progress > 0.35f)
                    {
                        AudioManager.PlayAt(SoundId.BurnWarning, position, 0.5f);
                        sound.NextTick = now + Mathf.Lerp(0.9f, 0.35f, progress);
                    }
                }
                sound.Item = item;
                sound.Progress = progress;
            }
        }
    }
}
