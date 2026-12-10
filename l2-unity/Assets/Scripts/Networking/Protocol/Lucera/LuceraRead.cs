using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public static class LuceraRead
{

        public static void ActivateKey(InterludeKeyDto packet)
        {
            if (packet == null || !packet.AuthAllowed)
            {
                return;
            }

            if (IncomingPacketActions.Game == null || IncomingPacketActions.Login == null)
            {
                UnityEngine.Debug.LogWarning("[Lucera] KeyPacket sin Game/Login listos");
                return;
            }

            if (packet.UseBlowfish)
            {
                byte[] equalsKey = BlowFishStaticKey.GetCreateFullKeyBlowFish(packet.BlowFishKey);
                IncomingPacketActions.Game.EnableCrypt(equalsKey);
            }

            IncomingPacketActions.Game.Send(new AuthLoginCommand(
                IncomingPacketActions.Login.Account,
                IncomingPacketActions.Game.PlayKey1,
                IncomingPacketActions.Game.PlayKey2,
                IncomingPacketActions.Game.SessionKey1,
                IncomingPacketActions.Game.SessionKey2));
        }

        public static Shortcut ParseShortcutEntry(PacketReader reader)
        {
            int type = reader.ReadI();
            int worldSlot = reader.ReadI();
            int slot = worldSlot % 12;
            int page = worldSlot / 12;
            int id = reader.ReadI();
            int level = 0;
            if (type == Shortcut.TYPE_ITEM)
            {
                for (int i = 0; i < 7; i++) reader.ReadI();
            }
            else if (type == Shortcut.TYPE_SKILL)
            {
                level = reader.ReadI();
                reader.ReadI(); // reuse group
                reader.ReadB();
                reader.ReadI(); // character type
            }
            else
            {
                reader.ReadI(); // character type
            }

            int clientType = type == Shortcut.TYPE_ITEM || type == Shortcut.TYPE_SKILL ? type : Shortcut.TYPE_ACTION;
            return new Shortcut(slot, page, clientType, id, level);
        }

        public static ItemInstance ParseItem(PacketReader reader)
        {
            byte flags = reader.ReadB();
            int objectId = reader.ReadI();
            int itemId = reader.ReadI();
            byte equipSlot = reader.ReadB();
            long count = reader.ReadLOther();
            byte type2 = reader.ReadB();
            reader.ReadB(); // custom type 1
            int equipped = reader.ReadSh();
            long bodyPart = reader.ReadLOther();
            int enchant = reader.ReadB();
            reader.ReadB(); // custom type 2
            reader.ReadI(); // shadow lifetime
            int temporalLifeTime = reader.ReadI();
            reader.ReadB();
            reader.ReadB();
            reader.ReadB();

            if ((flags & 1) != 0)
            {
                reader.ReadI();
                reader.ReadI();
            }

            if ((flags & 2) != 0)
            {
                for (int i = 0; i < 8; i++) reader.ReadSh();
            }

            if ((flags & 4) != 0)
            {
                reader.ReadI();
                reader.ReadI();
                reader.ReadI();
            }

            if ((flags & 8) != 0)
            {
                reader.ReadI();
            }

            if ((flags & 16) != 0)
            {
                int ensoul = reader.ReadB();
                if (ensoul == 1) reader.ReadI();
                else if (ensoul == 2)
                {
                    reader.ReadI();
                    reader.ReadI();
                }

                int special = reader.ReadB();
                if (special == 1) reader.ReadI();
            }

            bool isEquipped = equipped == 1;
            ItemCategory category = ItemsType.ParceCategory(type2);
            ItemSlot slot = ItemsType.ParceSlot((int)bodyPart);
            ItemLocation location = isEquipped ? ItemLocation.Equipped : ItemLocation.Inventory;
            return new ItemInstance(
                objectId,
                itemId,
                location,
                equipSlot,
                (int)count,
                category,
                isEquipped,
                slot,
                enchant,
                temporalLifeTime);
        }

        public static void ReadMultiSellElements(PacketReader reader)
        {
            for (int i = 0; i < 8; i++) reader.ReadSh();
        }

        public static string ReadSizedString(PacketReader reader)
        {
            int length = reader.ReadSh();
            if (length <= 0)
            {
                return string.Empty;
            }

            return Encoding.Unicode.GetString(reader.ReadB(length * 2));
        }

        public static bool MaskBit(byte[] mask, int index, int bit)
        {
            return index < mask.Length && (mask[index] & bit) != 0;
        }
}
