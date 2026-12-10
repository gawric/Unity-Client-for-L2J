using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x30)]
public sealed class LuceraNpcSayReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        int objectId = reader.ReadI();
        int chatType = reader.ReadI();
        int npcId = reader.ReadI() - 1000000;
        reader.ReadI(); // npc string id (-1 = texto libre)
        string text = string.Empty;
        bool first = true;
        while (reader.Remaining > 0)
        {
            string part = reader.ReadOtherS();
            if (first) { text = part; first = false; }
        }

        return new NpcSayDto(objectId, chatType, npcId, text);
    
    }
}
