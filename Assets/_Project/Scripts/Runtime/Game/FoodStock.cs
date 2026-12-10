using System;
using MonsterKitchen.Data;
using Unity.Netcode;

namespace MonsterKitchen.Game
{
    /// <summary>두 플레이어가 함께 쓰는 속성 음식 재고(불 · 물 · 풀)</summary>
    [Serializable]
    public struct FoodStock : INetworkSerializable, IEquatable<FoodStock>
    {
        public int Fire;
        public int Water;
        public int Grass;

        public FoodStock(int fire, int water, int grass)
        {
            Fire = fire;
            Water = water;
            Grass = grass;
        }

        public int this[Element element]
        {
            get => element switch
            {
                Element.Fire => Fire,
                Element.Water => Water,
                _ => Grass,
            };
            set
            {
                switch (element)
                {
                    case Element.Fire: Fire = value; break;
                    case Element.Water: Water = value; break;
                    default: Grass = value; break;
                }
            }
        }

        public int Total => Fire + Water + Grass;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Fire);
            serializer.SerializeValue(ref Water);
            serializer.SerializeValue(ref Grass);
        }

        public bool Equals(FoodStock other) => Fire == other.Fire && Water == other.Water && Grass == other.Grass;
        public override bool Equals(object obj) => obj is FoodStock other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Fire, Water, Grass);
        public override string ToString() => $"불 {Fire} · 물 {Water} · 풀 {Grass}";
    }
}
