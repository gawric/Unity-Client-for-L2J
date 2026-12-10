using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0xD0)]
public sealed class LuceraMultiSellListReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        reader.ReadB();
        int listId = reader.ReadI();
        reader.ReadB();
        int page = reader.ReadI();
        int pageSize = reader.ReadI();
        reader.ReadI(); // MULTISELL_SIZE
        int count = reader.ReadI();
        reader.ReadB();
        reader.ReadB();
        reader.ReadI();
        List<MultiSellData> entries = new List<MultiSellData>(count);
        for (int e = 0; e < count; e++)
        {
            reader.ReadI(); // entry id
            reader.ReadB();
            reader.ReadSh();
            reader.ReadI();
            reader.ReadI();
            LuceraRead.ReadMultiSellElements(reader);
            reader.ReadB();
            reader.ReadB();
            int productCount = reader.ReadSh();
            int ingredientCount = reader.ReadSh();
            List<ItemInstance> products = new List<ItemInstance>(productCount);
            for (int i = 0; i < productCount; i++)
            {
                int itemId = reader.ReadI();
                reader.ReadLOther(); // body part
                int type2 = reader.ReadSh();
                int itemCount = (int)reader.ReadLOther();
                int enchant = reader.ReadSh();
                reader.ReadI();
                reader.ReadI();
                reader.ReadI();
                LuceraRead.ReadMultiSellElements(reader);
                reader.ReadB();
                reader.ReadB();
                products.Add(new ItemInstance(0, itemId, ItemLocation.Trade, i, itemCount,
                    ItemsType.ParceCategory(type2), false, ItemSlot.none, enchant, 9999));
            }

            List<Ingredient> ingredients = new List<Ingredient>(ingredientCount);
            for (int i = 0; i < ingredientCount; i++)
            {
                int itemId = reader.ReadI();
                int type2 = reader.ReadSh();
                int itemCount = (int)reader.ReadLOther();
                int enchant = reader.ReadSh();
                reader.ReadI();
                reader.ReadI();
                LuceraRead.ReadMultiSellElements(reader);
                reader.ReadB();
                reader.ReadB();
                ingredients.Add(new Ingredient(itemId, type2, itemCount, enchant));
            }

            entries.Add(new MultiSellData(products, ingredients));
        }

        return new MultiSellListDto(listId, page, pageSize, 0, entries);
    
    }
}
