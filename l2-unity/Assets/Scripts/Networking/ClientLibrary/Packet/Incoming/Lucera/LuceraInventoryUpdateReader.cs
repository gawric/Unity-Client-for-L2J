using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x21)]
public sealed class LuceraInventoryUpdateReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        reader.ReadB(); // F2
        reader.ReadI(); // size
        int count = reader.ReadI();
        Dictionary<int, ItemInstance> items = new Dictionary<int, ItemInstance>();
        Dictionary<int, ItemInstance> equip = new Dictionary<int, ItemInstance>();
        for (int i = 0; i < count; i++)
        {
            int lastChange = reader.ReadSh();
            ItemInstance item = LuceraRead.ParseItem(reader);
            if (item == null)
            {
                continue;
            }

            item.LastChange = lastChange;
            if (item.Equipped)
            {
                equip[item.ObjectId] = item;
            }
            else
            {
                items[item.ObjectId] = item;
            }
        }

        return new InventoryUpdateDto(items, equip);
    
    }
}
