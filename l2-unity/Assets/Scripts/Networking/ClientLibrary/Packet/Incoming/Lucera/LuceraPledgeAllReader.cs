using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x5A)]
public sealed class LuceraPledgeAllReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        int isMainClan = reader.ReadI();
        int clanId = reader.ReadI();
        int requestId = reader.ReadI();
        int subUnitId = reader.ReadI();
        string subUnitName = reader.ReadOtherS();
        string leaderName = reader.ReadOtherS();
        int crestId = reader.ReadI();
        int level = reader.ReadI();
        int castle = reader.ReadI();
        reader.ReadI(); // unknown
        int hideout = reader.ReadI();
        reader.ReadI(); // unknown
        int rank = reader.ReadI();
        int reputation = reader.ReadI();
        int disband = reader.ReadI();
        reader.ReadI(); // unknown
        int allyId = reader.ReadI();
        string allyName = reader.ReadOtherS();
        int allyCrest = reader.ReadI();
        int war = reader.ReadI();
        reader.ReadI(); // unknown
        int count = reader.ReadI();
        List<ClanMember> members = new List<ClanMember>(count);
        for (int i = 0; i < count; i++)
        {
            string name = reader.ReadOtherS();
            int memberLevel = reader.ReadI();
            int classId = reader.ReadI();
            int sex = reader.ReadI();
            int race = reader.ReadI();
            int online = reader.ReadI();
            int sponsor = reader.ReadI();
            members.Add(new ClanMember(name, memberLevel, classId, sex, race, online, sponsor));
        }

        return new PledgeShowMemberListAllDto(
            isMainClan, clanId, subUnitId, subUnitName, leaderName, requestId,
            crestId, level, castle, hideout, rank, reputation, disband,
            allyId, allyName, allyCrest, war == 1, members);
    
    }
}
