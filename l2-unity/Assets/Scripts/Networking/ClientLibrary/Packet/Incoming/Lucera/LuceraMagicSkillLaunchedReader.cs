using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x54)]
public sealed class LuceraMagicSkillLaunchedReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        reader.ReadI(); // unknown
        int caster = reader.ReadI();
        int skillId = reader.ReadI();
        int skillLevel = reader.ReadI();
        int count = reader.ReadI();
        int[] targets = new int[count];
        for (int i = 0; i < count; i++)
        {
            targets[i] = reader.ReadI();
        }

        return new MagicSkillLaunchedDto(caster, skillId, skillLevel, targets);
    
    }
}
