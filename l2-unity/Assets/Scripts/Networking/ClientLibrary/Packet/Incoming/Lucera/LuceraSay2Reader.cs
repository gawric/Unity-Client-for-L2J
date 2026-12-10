using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x4A)]
public sealed class LuceraSay2Reader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        // Say2.java: ordinales de ChatType -> TELL=2, CLAN=4, ALLIANCE=9, SYSTEM_MESSAGE=11.
        int objectId = reader.ReadI();
        int chatType = reader.ReadI();
        if (chatType == 11)
        {
            reader.ReadI(); // id del mensaje de sistema
            reader.ReadI();
            return new CreatureSayDto(objectId, chatType, string.Empty, string.Empty);
        }

        string sender = reader.ReadOtherS();
        reader.ReadI(); // npc string id
        string text = string.Empty;
        if (chatType == 2)
        {
            text = reader.ReadOtherS();
            int flags = reader.ReadB();
            if ((flags & 0x10) == 0) reader.ReadB();
            return new CreatureSayDto(objectId, chatType, sender, text);
        }

        int tail = chatType == 4 || chatType == 9 ? 1 : 0; // CLAN/ALLIANCE terminan con C 0
        bool first = true;
        while (reader.Remaining > tail)
        {
            string part = reader.ReadOtherS();
            if (first) { text = part; first = false; }
        }

        if (tail == 1) reader.ReadB();
        return new CreatureSayDto(objectId, chatType, sender, text);
    
    }
}
