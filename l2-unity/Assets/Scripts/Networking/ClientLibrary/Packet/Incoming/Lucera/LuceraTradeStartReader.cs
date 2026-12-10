using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x14)]
public sealed class LuceraTradeStartReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        int variant = reader.ReadB();
        if (variant == 1)
        {
            int player = reader.ReadI();
            reader.ReadB();
            reader.ReadB();
            reader.ReadB();
            reader.ReadSh();
            reader.ReadB();
            return new TradeStartDto(player, new List<ItemInstance>());
        }

        int playerId = reader.ReadI();
        int count = reader.ReadSh();
        reader.ReadB();
        reader.ReadB();
        List<ItemInstance> items = new List<ItemInstance>(count);
        for (int i = 0; i < count; i++)
        {
            ItemInstance item = LuceraRead.ParseItem(reader);
            if (item != null)
            {
                items.Add(item);
            }
        }

        return new TradeStartDto(playerId, items);
    
    }
}
