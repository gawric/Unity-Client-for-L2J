using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x5C)]
public sealed class LuceraPledgeMemberAddReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        string name = reader.ReadOtherS();
        int level = reader.ReadI();
        int classId = reader.ReadI();
        int online = reader.ReadI();
        int pledgeType = reader.ReadI();
        int race = reader.ReadI();
        int sex = reader.ReadI();
        return new PledgeShowMemberListAddDto(name, level, classId, online, pledgeType, race, sex);
    
    }
}
