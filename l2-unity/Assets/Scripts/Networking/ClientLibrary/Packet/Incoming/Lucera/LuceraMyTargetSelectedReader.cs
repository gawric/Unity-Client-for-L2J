using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0xB9)]
public sealed class LuceraMyTargetSelectedReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        reader.ReadI(); // unknown
        int targetId = reader.ReadI();
        int color = reader.ReadSh();
        reader.ReadI(); // unknown
        return new MyTargetSelectDto(targetId, color);
    
    }
}
