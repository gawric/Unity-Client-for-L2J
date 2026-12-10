using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x45)]
public sealed class LuceraShortCutInitReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        ShortCutInitDto dto = new ShortCutInitDto();
        int count = reader.ReadI();
        for (int i = 0; i < count; i++)
        {
            dto.ShortCuts.Add(LuceraRead.ParseShortcutEntry(reader));
        }

        return dto;
    
    }
}
