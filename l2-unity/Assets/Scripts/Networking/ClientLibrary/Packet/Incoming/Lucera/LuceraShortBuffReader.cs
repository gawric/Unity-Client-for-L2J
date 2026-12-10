using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0xFA)]
public sealed class LuceraShortBuffReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        int id = reader.ReadI();
        int level = reader.ReadSh();
        reader.ReadSh(); // sub level
        int duration = reader.ReadI();
        return new ShortBuffStatusUpdateDto(id, level, duration);
    
    }
}
