using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x05)]
public sealed class LuceraSpawnItemReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        int objectId = reader.ReadI();
        int itemId = reader.ReadI();
        int x = reader.ReadI();
        int y = reader.ReadI();
        int z = reader.ReadI();
        int stackable = reader.ReadI();
        int count = (int)reader.ReadLOther();
        int unknown = reader.ReadI();
        reader.ReadB();
        reader.ReadB();
        reader.ReadB();
        return new SpawnItemDto(objectId, itemId, x, y, z, stackable != 0, count, unknown);
    
    }
}
