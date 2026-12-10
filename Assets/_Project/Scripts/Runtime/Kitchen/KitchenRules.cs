using System;
using MonsterKitchen.Data;

namespace MonsterKitchen.Kitchen
{
    /// <summary>주방 규칙 중 다른 시스템(웨이브)에 따라 바뀌는 값</summary>
    public static class KitchenRules
    {
        /// <summary>지금 러시 웨이브인지 알려 주는 함수(웨이브 관리자가 넣어 준다)</summary>
        public static Func<bool> IsRushActive { get; set; }

        public static bool RushActive => IsRushActive != null && IsRushActive();

        /// <summary>러시 웨이브 동안 납품 보상 2배(기획서 2.2)</summary>
        public static int DeliveryMultiplier
            => RushActive && GameDatabase.Current != null ? GameDatabase.Current.balance.rushRewardMultiplier : 1;
    }
}
