using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x23)]
public sealed class LuceraTargetSelectedReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        reader.ReadI(); // F2
        int target = reader.ReadI();
        reader.ReadI();
        reader.ReadI();
        reader.ReadI();
        reader.ReadI();
        return new MyTargetSelectDto(target, 0);
    
    }
}
