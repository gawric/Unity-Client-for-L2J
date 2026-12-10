using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0xF5)]
public sealed class LuceraShopPreviewListReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        int listId = reader.ReadI();
        reader.ReadLOther();
        int money = reader.ReadI();
        int count = reader.ReadSh();
        List<Product> products = new List<Product>(count);
        for (int i = 0; i < count; i++)
        {
            int itemId = reader.ReadI();
            int type2 = reader.ReadSh();
            reader.ReadLOther();
            long price = reader.ReadLOther();
            products.Add(new Product(0, 0, 1, type2, 0, 0, 0, (int)price, itemId));
        }

        return new ShopPreviewListDto(money, listId, products);
    
    }
}
