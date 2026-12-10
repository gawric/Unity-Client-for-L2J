using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x42)]
public sealed class LuceraWarehouseWithdrawReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        int variant = reader.ReadB();
        int whType = 0;
        int adena = 0;
        int count;
        if (variant == 1)
        {
            whType = reader.ReadSh();
            adena = (int)reader.ReadLOther();
            reader.ReadI();
            count = reader.ReadI();
        }
        else
        {
            if (variant != 4) reader.ReadSh();
            reader.ReadI();
            count = reader.ReadI();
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

        return new WarehouseWithdrawListDto(whType, adena, products);
    
    }
}
