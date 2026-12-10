using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x17)]
public sealed class LuceraGetItemReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        GetItemDto dto = new GetItemDto();
        dto.ReadFrom(reader);
        return dto;
    
    }
}
