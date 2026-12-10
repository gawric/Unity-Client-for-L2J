using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x0D)]
public sealed class LuceraNewCharacterSuccessReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        CharTemplatesDto dto = new CharTemplatesDto();
        int size = reader.ReadI();
        for (int i = 0; i < size; i++)
        {
            PlayerTemplates template = new PlayerTemplates();
            template.Race = reader.ReadI();
            template.SetClassId(reader.ReadI());
            reader.ReadI(); // str max
            template.Base_str = reader.ReadI();
            reader.ReadI(); // str min
            reader.ReadI(); // dex max
            template.Base_dex = reader.ReadI();
            reader.ReadI(); // dex min
            reader.ReadI(); // con max
            template.Base_con = reader.ReadI();
            reader.ReadI(); // con min
            reader.ReadI(); // int max
            template.Base_int = reader.ReadI();
            reader.ReadI(); // int min
            reader.ReadI(); // wit max
            template.Base_wit = reader.ReadI();
            reader.ReadI(); // wit min
            reader.ReadI(); // men max
            template.Base_men = reader.ReadI();
            reader.ReadI(); // men min
            dto.PlayerTemplates.Add(template);
        }

        return dto;
    
    }
}
