using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x90)]
public sealed class LuceraAcquireSkillListReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        AcquireSkillListDto dto = new AcquireSkillListDto();
        int count = reader.ReadSh();
        for (int i = 0; i < count; i++)
        {
            int id = reader.ReadI();
            int level = reader.ReadSh();
            long cost = reader.ReadLOther();
            int minLevel = reader.ReadB();
            reader.ReadSh(); // unknown
            int hasItem = reader.ReadB();
            if (hasItem == 1)
            {
                reader.ReadI(); // item id
                reader.ReadLOther(); // item count
            }

            reader.ReadB(); // unknown
            dto.AcquireList.Add(new OtherModel(
                new AcquireData(id, level, minLevel, (int)cost, (int)AcquireSkillType.USUAL)));
        }

        return dto;
    
    }
}
