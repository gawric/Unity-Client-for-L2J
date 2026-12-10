using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x00)]
public sealed class LuceraDieReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        DieDto dto = new DieDto();
        dto.ReadFrom(reader);
        reader.ReadI();
        reader.ReadI();
        reader.ReadI();
        reader.ReadB();
        reader.ReadI();
        reader.ReadI();
        return dto;
    
    }
}
