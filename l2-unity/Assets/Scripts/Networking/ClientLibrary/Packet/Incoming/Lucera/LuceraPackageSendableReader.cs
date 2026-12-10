using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0xD2)]
public sealed class LuceraPackageSendableReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        int variant = reader.ReadB();
        int playerObject;
        int adena = 0;
        int count;
        if (variant == 2)
        {
            playerObject = reader.ReadI();
            count = reader.ReadI();
        }
        else
        {
            playerObject = reader.ReadI();
            adena = (int)reader.ReadLOther();
            reader.ReadI();
            count = 0;
        }

        List<Product> products = new List<Product>(count);
        for (int i = 0; i < count; i++)
        {
            ItemInstance item = LuceraRead.ParseItem(reader);
            reader.ReadI();
            if (item != null)
            {
                products.Add(new Product(0, item.ObjectId, item.Count,
                    (int)item.Category, 0, (int)item.BodyPart, item.EnchantLevel, 0, item.ItemId));
            }
        }

        return new PackageSendableListDto(playerObject, adena, products);
    
    }
}
