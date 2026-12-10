namespace MonsterKitchen.Game
{
    public enum GamePhase : byte
    {
        /// <summary>방에 모여 준비하는 중</summary>
        Lobby,
        /// <summary>웨이브 진행 중(정비 시간 포함)</summary>
        Playing,
        /// <summary>클리어 또는 패배 후 결과 화면</summary>
        GameOver,
    }
}
