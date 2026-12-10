using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x89)]
public sealed class LuceraPledgeInfoReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        reader.ReadI(); // request id
        PledgeInfoDto dto = new PledgeInfoDto();
        dto.ReadFrom(reader);
        return dto;
    
    }
}
