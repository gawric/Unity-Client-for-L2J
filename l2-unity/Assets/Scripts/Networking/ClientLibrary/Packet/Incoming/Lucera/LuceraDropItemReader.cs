using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x16)]
public sealed class LuceraDropItemReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        int charObjId = reader.ReadI();
        int objectId = reader.ReadI();
        int itemId = reader.ReadI();
        int x = reader.ReadI();
        int y = reader.ReadI();
        int z = reader.ReadI();
        int stackable = reader.ReadB();
        int count = (int)reader.ReadLOther();
        int unknown = reader.ReadB();
        reader.ReadB();
        reader.ReadB();
        reader.ReadB();
        return new DropItemDto(charObjId, objectId, itemId, x, y, z, stackable != 0, count, unknown);
    
    }
}
