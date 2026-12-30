using System;
using Unity.Netcode;

namespace HaemulBibim.Board
{
    /// <summary>기획표의 아이템 12개와 나중에 더한 2개. ItemCatalog의 순서와 같다.</summary>
    public enum BoardItemType : byte
    {
        Pickpocket, // 소매치기 장갑
        PayCut,     // 감봉 통지서
        Reroll,     // 한 번 더
        Lottery,    // 복권
        Insurance,  // 보험증
        GoldenPig,  // 황금 돼지
        Protein,    // 단백질 보충제
        Vitamin,    // 영양제
        Textbook,   // 전공 서적
        Banana,     // 바나나 껍질
        Shield,     // 방패
        Challenge,  // 도전장
        Taxi,       // 콜택시
        GoldenDice  // 황금 주사위
    }

    /// <summary>한 사람에게 걸려 있는 효과. 모두에게 보인다.</summary>
    public struct BoardItemEffects : INetworkSerializable, IEquatable<BoardItemEffects>
    {
        public ulong ClientId;
        public bool PayCut, GoldenPig, Banana;
        public byte JailTurns;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ClientId);
            serializer.SerializeValue(ref PayCut);
            serializer.SerializeValue(ref GoldenPig);
            serializer.SerializeValue(ref Banana);
            serializer.SerializeValue(ref JailTurns);
        }

        public bool Equals(BoardItemEffects other) =>
            ClientId == other.ClientId && PayCut == other.PayCut && GoldenPig == other.GoldenPig &&
            Banana == other.Banana && JailTurns == other.JailTurns;
    }

    public enum ItemMoment : byte
    {
        Used,     // 아이템을 썼다
        Shielded, // 방패가 막았다
        Insured,  // 보험증이 손실을 막았다
        Doubled,  // 황금 돼지로 수입이 늘었다
        Cut,      // 감봉으로 수입이 줄었다
        Halved,   // 바나나로 이동이 줄었다
        Savings,  // 적금 만기
        Debt      // 대출 상환
    }

    /// <summary>모두에게 잠깐 보여 줄 일 하나</summary>
    public struct ItemShow : INetworkSerializable
    {
        public ItemMoment Moment;
        public BoardItemType Item;
        public ulong From, To;
        /// <summary>돈의 변화. Halved일 때는 줄어든 뒤의 칸 수</summary>
        public int Amount;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Moment);
            serializer.SerializeValue(ref Item);
            serializer.SerializeValue(ref From);
            serializer.SerializeValue(ref To);
            serializer.SerializeValue(ref Amount);
        }
    }
}
