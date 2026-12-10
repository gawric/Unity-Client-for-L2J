using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x91)]
public sealed class LuceraAcquireSkillInfoReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        int id = reader.ReadI();
        int level = reader.ReadI();
        long cost = reader.ReadLOther();
        reader.ReadI(); // id 2
        int count = reader.ReadI();
        List<RequiredSkillInfo> required = new List<RequiredSkillInfo>(count);
        for (int i = 0; i < count; i++)
        {
            int type = reader.ReadI();
            int itemId = reader.ReadI();
            long itemCount = reader.ReadLOther();
            int unk = reader.ReadI();
            required.Add(new RequiredSkillInfo(type, itemId, (int)itemCount, unk));
        }

        return new AcquireSkillInfoDto(id, level, (int)cost, 0, required);
    
    }
}
