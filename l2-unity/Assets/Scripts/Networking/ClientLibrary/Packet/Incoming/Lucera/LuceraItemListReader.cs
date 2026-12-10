using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x11)]
public sealed class LuceraItemListReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        // Lucera 166 (ItemList.java): C sendType; 1 = cabecera (D showWindow, D size) SIN ítems;
        // 2 = D size, D size + los ítems. El cliente recibe primero el 1 y después el 2.
        int sendType = reader.ReadB();
        bool showWindow;
        int itemCount;
        if (sendType == 1)
        {
            showWindow = reader.ReadI() != 0;
            reader.ReadI(); // size total
            itemCount = 0;
        }
        else
        {
            showWindow = false;
            reader.ReadI(); // size
            itemCount = reader.ReadI();
        }

        Dictionary<int, ItemInstance> items = new Dictionary<int, ItemInstance>();
        Dictionary<int, ItemInstance> equip = new Dictionary<int, ItemInstance>();
        for (int i = 0; i < itemCount; i++)
        {
            ItemInstance item = LuceraRead.ParseItem(reader);
            if (item == null)
            {
                continue;
            }

            if (item.Equipped)
            {
                if (!equip.ContainsKey(item.ObjectId))
                {
                    equip.Add(item.ObjectId, item);
                }
            }
            else if (!items.ContainsKey(item.ObjectId))
            {
                items.Add(item.ObjectId, item);
            }
        }

        int extra = reader.ReadSh();
        if (extra > 0)
        {
            reader.ReadB();
            for (int i = 0; i < extra; i++) reader.ReadI();
        }

        return new ItemListDto(showWindow, items, equip);
    
    }
}
