using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x2E)]
public sealed class LuceraKeyPacketReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        bool auth = reader.ReadB() != 0;
        long key = reader.ReadLOther();
        reader.ReadI(); // 1
        reader.ReadI(); // 0
        reader.ReadB(); // 0
        reader.ReadI(); // 0
        reader.ReadB(); // mask
        reader.ReadB();
        reader.ReadB();
        InterludeKeyDto dto = new InterludeKeyDto(auth, BitConverter.GetBytes(key), true, 0);
        LuceraRead.ActivateKey(dto);
        return dto;
    
    }
}
