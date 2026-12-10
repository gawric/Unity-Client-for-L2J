using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x0C)]
public sealed class LuceraNpcInfoReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        NpcInfoDto dto = new NpcInfoDto();
        dto.Identity.Id = reader.ReadI();
        reader.ReadB(); // show spawn animation
        reader.ReadSh(); // mask count
        byte[] mask = reader.ReadB(5);
        reader.ReadB(); // first group block size

        if (LuceraRead.MaskBit(mask, 0, 0x40)) reader.ReadB(); // attackable
        if (LuceraRead.MaskBit(mask, 0, 0x20)) reader.ReadI(); // unknown
        if (LuceraRead.MaskBit(mask, 3, 0x02)) dto.Identity.Title = reader.ReadOtherS();
        reader.ReadSh(); // second group block size

        if (LuceraRead.MaskBit(mask, 0, 0x80))
        {
            dto.Identity.NpcId = reader.ReadI() - 1000000;
            dto.Identity.SetHideHp(dto.Identity.NpcId);
        }

        int x = 0;
        int y = 0;
        int z = 0;
        if (LuceraRead.MaskBit(mask, 0, 0x08))
        {
            x = reader.ReadI();
            y = reader.ReadI();
            z = reader.ReadI();
            dto.Identity.SetL2jPos(x, y, z);
        }

        if (LuceraRead.MaskBit(mask, 0, 0x04))
        {
            float heading = reader.ReadI();
            dto.Identity.OrigHeading = VectorUtils.HeadingToUnityQuaternionForNpc(heading);
            dto.Identity.Heading = UnityEngine.Quaternion.Euler(0, dto.Identity.OrigHeading, 0);
        }

        if (LuceraRead.MaskBit(mask, 0, 0x02)) reader.ReadI(); // unknown
        if (LuceraRead.MaskBit(mask, 0, 0x01))
        {
            dto.Stats.MAtkSpd = reader.ReadI();
            dto.Stats.PAtkSpd = reader.ReadI();
        }

        if (LuceraRead.MaskBit(mask, 1, 0x80))
        {
            float moveAnim = reader.ReadF();
            float atkSpeed = reader.ReadF();
            dto.Stats.WalkRealSpeed = moveAnim;
            dto.Stats.RunRealSpeed = moveAnim;
            dto.Stats.PAtkRealSpeed = atkSpeed;
        }

        if (LuceraRead.MaskBit(mask, 1, 0x40))
        {
            int rhand = reader.ReadI();
            reader.ReadI(); // chest
            int lhand = reader.ReadI();
            dto.Appearance.RHand = rhand;
            dto.Appearance.LHand = lhand;
        }

        if (LuceraRead.MaskBit(mask, 1, 0x20)) reader.ReadB(); // dead
        if (LuceraRead.MaskBit(mask, 1, 0x10)) dto.Identity.IsRunning = reader.ReadB() == 1;
        if (LuceraRead.MaskBit(mask, 1, 0x02)) reader.ReadB(); // flying
        if (LuceraRead.MaskBit(mask, 1, 0x01)) reader.ReadB(); // ordinal
        if (LuceraRead.MaskBit(mask, 2, 0x80)) reader.ReadI(); // enchant
        if (LuceraRead.MaskBit(mask, 2, 0x40)) reader.ReadI(); // flying 2
        if (LuceraRead.MaskBit(mask, 2, 0x20)) reader.ReadI(); // clone
        if (LuceraRead.MaskBit(mask, 2, 0x10)) reader.ReadI(); // pet
        if (LuceraRead.MaskBit(mask, 2, 0x02)) reader.ReadI(); // state
        if (LuceraRead.MaskBit(mask, 2, 0x01)) reader.ReadI(); // transformation

        if (LuceraRead.MaskBit(mask, 3, 0x80)) dto.Status.SetHp(reader.ReadI());
        if (LuceraRead.MaskBit(mask, 3, 0x40)) dto.Status.SetMp(reader.ReadI());
        if (LuceraRead.MaskBit(mask, 3, 0x20)) dto.Stats.MaxHp = reader.ReadI();
        if (LuceraRead.MaskBit(mask, 3, 0x10)) dto.Stats.MaxMp = reader.ReadI();
        if (LuceraRead.MaskBit(mask, 3, 0x08)) dto.Identity.SummonState = reader.ReadB();
        if (LuceraRead.MaskBit(mask, 3, 0x04))
        {
            reader.ReadI();
            reader.ReadI();
        }

        if (LuceraRead.MaskBit(mask, 0, 0x10)) dto.Identity.Name = reader.ReadOtherS();
        if (LuceraRead.MaskBit(mask, 3, 0x01)) reader.ReadI();
        if (LuceraRead.MaskBit(mask, 4, 0x80)) reader.ReadI();
        if (LuceraRead.MaskBit(mask, 4, 0x40)) reader.ReadB();
        if (LuceraRead.MaskBit(mask, 4, 0x20)) reader.ReadI();
        if (LuceraRead.MaskBit(mask, 4, 0x10))
        {
            reader.ReadI();
            reader.ReadI();
            reader.ReadI();
            reader.ReadI();
            reader.ReadI();
        }

        if (LuceraRead.MaskBit(mask, 4, 0x04)) reader.ReadB();
        if (LuceraRead.MaskBit(mask, 4, 0x08))
        {
            int length = reader.ReadSh();
            for (int i = 0; i < length; i++) reader.ReadSh();
        }

        return dto;
    
    }
}
