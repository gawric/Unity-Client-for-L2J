using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x18)]
public sealed class LuceraStatusUpdateReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        StatusUpdateDto dto = new StatusUpdateDto();
        dto.ObjectId = reader.ReadI();
        reader.ReadI(); // attacker object id
        reader.ReadB(); // hp/mp/cp flag
        int count = reader.ReadB();
        dto.Attributes = new List<StatusUpdate.Attribute>(count);
        for (int i = 0; i < count; i++)
        {
            int id = reader.ReadB();
            int value = reader.ReadI();
            dto.Attributes.Add(new StatusUpdate.Attribute(id, value));
        }

        return dto;
    
    }
}
