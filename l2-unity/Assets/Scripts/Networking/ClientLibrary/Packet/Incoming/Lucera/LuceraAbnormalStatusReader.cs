using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x85)]
public sealed class LuceraAbnormalStatusReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        AbnormalStatusUpdateDto dto = new AbnormalStatusUpdateDto();
        int count = reader.ReadSh();
        for (int i = 0; i < count; i++)
        {
            int id = reader.ReadI();
            int level = reader.ReadSh();
            reader.ReadI(); // client abnormal id
            int duration = reader.ReadSh();
            if (duration == 0x7FFF)
            {
                duration = reader.ReadI();
            }
            dto.ListEffect.Add(new EffectHolder(id, level, duration));
        }

        return dto;
    
    }
}
