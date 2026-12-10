using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x62)]
public sealed class LuceraSystemMessageReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        int id = reader.ReadSh();
        int count = reader.ReadB();
        SMParam[] parameters = new SMParam[count];
        for (int i = 0; i < count; i++)
        {
            int type = reader.ReadB();
            SMParam param = new SMParam((SMParam.SMParamType)type);
            switch (type)
            {
                case 0:
                case 12:
                    param.SetValue(reader.ReadOtherS());
                    break;
                case 4:
                    param.SetValue(new[] { reader.ReadI(), reader.ReadSh() });
                    break;
                case 6:
                    param.SetValue(reader.ReadLOther());
                    break;
                case 7:
                case 16:
                    param.SetValue(new[]
                    {
                        (float)reader.ReadI(),
                        (float)reader.ReadI(),
                        (float)reader.ReadI()
                    });
                    break;
                case 8:
                    param.SetValue(new[] { reader.ReadI(), reader.ReadSh(), reader.ReadSh() });
                    break;
                case 15:
                    param.SetValue(reader.ReadSh());
                    break;
                case 20:
                    param.SetValue(reader.ReadB());
                    break;
                default:
                    param.SetValue(reader.ReadI());
                    break;
            }

            parameters[i] = param;
        }

        return new SystemMessageDto(id, parameters);
    
    }
}
