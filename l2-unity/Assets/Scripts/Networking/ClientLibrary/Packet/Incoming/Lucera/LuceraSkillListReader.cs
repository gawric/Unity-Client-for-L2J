using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x5F)]
public sealed class LuceraSkillListReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        SkillListDto dto = new SkillListDto();
        int count = reader.ReadI();
        for (int i = 0; i < count; i++)
        {
            bool passive = reader.ReadI() == 1;
            int level = reader.ReadSh();
            reader.ReadSh(); // sub level
            int id = reader.ReadI();
            reader.ReadI(); // reuse delay group
            bool disabled = reader.ReadB() == 1;
            reader.ReadB(); // enchanted
            dto.Skills.Add(new SkillInstance(id, level, passive, disabled));
        }

        reader.ReadI(); // skill recién aprendida (SkillList.java, último writeD)
        return dto;
    
    }
}
