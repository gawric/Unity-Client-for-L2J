using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0xE9)]
public sealed class LuceraBuyListSeedReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        int money = (int)reader.ReadLOther();
        int manorId = reader.ReadI();
        reader.ReadI();
        int count = reader.ReadSh();
        List<Product> products = new List<Product>(count);
        for (int i = 0; i < count; i++)
        {
            ItemInstance item = LuceraRead.ParseItem(reader);
            long ownersPrice = reader.ReadLOther();
            if (item != null)
            {
                products.Add(new Product(0, item.ObjectId, item.Count,
                    (int)item.Category, 0, (int)item.BodyPart, item.EnchantLevel,
                    (int)ownersPrice, item.ItemId));
            }
        }

        return new BuyListSeedDto(manorId, money, products);
    
    }
}
