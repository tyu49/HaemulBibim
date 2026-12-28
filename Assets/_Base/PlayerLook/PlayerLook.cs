using System;
using Unity.Netcode;
using UnityEngine;

namespace HaemulBibim.Board
{
    /// <summary>
    /// 플레이어가 고른 모습. 값은 PlayerLookCatalog의 순번이다.
    /// 내 컴퓨터에 저장하고, 방에 들어갈 때 LobbyNetworkState를 통해 모두에게 전한다.
    /// </summary>
    public struct PlayerLook : INetworkSerializable, IEquatable<PlayerLook>
    {
        private const string BodyKey = "HaemulBibim.Look.Body";
        private const string EyesKey = "HaemulBibim.Look.Eyes";
        private const string AccessoryKey = "HaemulBibim.Look.Accessory";

        public byte Body;
        public byte Eyes;
        /// <summary>0은 악세서리 없음</summary>
        public byte Accessory;

        public static PlayerLook LoadMine()
        {
            var look = new PlayerLook
            {
                Body = (byte)PlayerPrefs.GetInt(BodyKey, PlayerLookCatalog.Instance.DefaultBody),
                Eyes = (byte)PlayerPrefs.GetInt(EyesKey, 0),
                Accessory = (byte)PlayerPrefs.GetInt(AccessoryKey, 0)
            };
            return PlayerLookCatalog.Instance.Validate(look);
        }

        public void SaveMine()
        {
            PlayerPrefs.SetInt(BodyKey, Body);
            PlayerPrefs.SetInt(EyesKey, Eyes);
            PlayerPrefs.SetInt(AccessoryKey, Accessory);
            PlayerPrefs.Save();
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Body);
            serializer.SerializeValue(ref Eyes);
            serializer.SerializeValue(ref Accessory);
        }

        public bool Equals(PlayerLook other) => Body == other.Body && Eyes == other.Eyes && Accessory == other.Accessory;
        public override bool Equals(object obj) => obj is PlayerLook other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Body, Eyes, Accessory);
    }
}
