using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x5B)]
public sealed class LuceraPledgeMemberUpdateReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        string name = reader.ReadOtherS();
        int level = reader.ReadI();
        int classId = reader.ReadI();
        int sex = reader.ReadI();
        reader.ReadI(); // object id
        int online = reader.ReadI();
        int pledgeType = reader.ReadI();
        int sponsor = reader.ReadI();
        return new PledgeShowMemberListUpdateDto(name, level, classId, sex, 0, online, pledgeType, sponsor);
    
    }
}
