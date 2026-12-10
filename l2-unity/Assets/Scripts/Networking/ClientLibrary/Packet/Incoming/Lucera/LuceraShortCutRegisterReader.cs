using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x44)]
public sealed class LuceraShortCutRegisterReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        return new ShortCutRegisterDto(LuceraRead.ParseShortcutEntry(reader));
    
    }
}
