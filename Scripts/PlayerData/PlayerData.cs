using Unity.Netcode;
using UnityEngine;
using Unity.Collections;

public struct PlayerData : INetworkSerializable, System.IEquatable<PlayerData>
{
   public ulong ClientId;
   public FixedString128Bytes PlayerName; // ชื่อผู้เล่น
   public Color PlayerColor;           // สีที่เลือก
   


   public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
   {
       serializer.SerializeValue(ref ClientId);
       serializer.SerializeValue(ref PlayerName);
       serializer.SerializeValue(ref PlayerColor);
       
   }
  
   public bool Equals(PlayerData other)
   {
       return ClientId.Equals(other.ClientId) && PlayerName.Equals(other.PlayerName) && PlayerColor.Equals(other.PlayerColor);
   }
}