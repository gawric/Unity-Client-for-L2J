using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0xF9)]
public sealed class LuceraEtcStatusUpdateReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        EtcStatusUpdateDto dto = new EtcStatusUpdateDto();
        reader.ReadB(); // charges
        dto.WeightPenalty[1] = reader.ReadI();
        reader.ReadB(); // weapon grade
        reader.ReadB(); // armor grade
        dto.DeathPenalty[1] = reader.ReadB();
        reader.ReadB(); // souls
        dto.ChatBanned = reader.ReadB();
        return dto;
    
    }
}
