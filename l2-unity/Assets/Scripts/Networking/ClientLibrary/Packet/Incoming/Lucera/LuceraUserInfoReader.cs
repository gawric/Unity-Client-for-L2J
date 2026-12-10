using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x32)]
public sealed class LuceraUserInfoReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        PlayerInfoInterlude info = new PlayerInfoInterlude
        {
            Identity = new EntityIdentity(),
            Status = new PlayerStatus(),
            Stats = new PlayerStats(),
            Appearance = new PlayerAppearance(),
        };

        info.Identity.Id = reader.ReadI();
        reader.ReadI(); // data size
        reader.ReadSh(); // mask count
        byte[] mask = reader.ReadB(3);

        if (LuceraRead.MaskBit(mask, 0, 0x80)) reader.ReadI(); // relation

        if (LuceraRead.MaskBit(mask, 0, 0x40))
        {
            reader.ReadSh(); // block length
            info.Identity.Name = LuceraRead.ReadSizedString(reader);
            reader.ReadB(); // is gm
            info.Appearance.Race = reader.ReadB();
            info.Appearance.Sex = reader.ReadB();
            info.Appearance.BaseClass = reader.ReadI();
            info.Identity.PlayerClass = reader.ReadI();
            info.Stats.Level = reader.ReadB();
        }

        if (LuceraRead.MaskBit(mask, 0, 0x20))
        {
            reader.ReadSh();
            info.Stats.Str = reader.ReadSh();
            info.Stats.Dex = reader.ReadSh();
            info.Stats.Con = reader.ReadSh();
            info.Stats.Int = reader.ReadSh();
            info.Stats.Wit = reader.ReadSh();
            info.Stats.Men = reader.ReadSh();
            reader.ReadSh(); // LUC
            reader.ReadSh(); // CHA
        }

        if (LuceraRead.MaskBit(mask, 0, 0x10))
        {
            reader.ReadSh();
            info.Stats.MaxHp = reader.ReadI();
            info.Stats.MaxMp = reader.ReadI();
            info.Stats.MaxCp = reader.ReadI();
        }

        if (LuceraRead.MaskBit(mask, 0, 0x08))
        {
            reader.ReadSh();
            info.Status.SetHp(reader.ReadI());
            info.Status.SetMp(reader.ReadI());
            info.Status.Cp = reader.ReadI();
            info.Stats.Sp = reader.ReadLOther();
            info.Stats.Exp = reader.ReadLOther();
            reader.ReadD(); // exp percent
            info.Stats.MaxExp = LevelServer.GetExp(info.Stats.Level + 1);
        }

        if (LuceraRead.MaskBit(mask, 0, 0x04))
        {
            reader.ReadSh();
            reader.ReadB(); // weapon enchant
            reader.ReadB(); // armor enchant
        }

        if (LuceraRead.MaskBit(mask, 0, 0x02))
        {
            reader.ReadSh();
            PacketBlocks.ReadHairFace(reader, info.Appearance);
            reader.ReadB(); // hide head accessories
        }

        if (LuceraRead.MaskBit(mask, 0, 0x01))
        {
            reader.ReadSh();
            reader.ReadB(); // mount
            reader.ReadB(); // private store
            reader.ReadB(); // dwarf craft
            reader.ReadB();
        }

        if (LuceraRead.MaskBit(mask, 1, 0x80))
        {
            reader.ReadSh();
            reader.ReadSh(); // weapon bonus
            info.Stats.PAtk = reader.ReadI();
            info.Stats.PAtkSpd = reader.ReadI();
            info.Stats.PDef = reader.ReadI();
            info.Stats.PEvasion = reader.ReadI();
            info.Stats.PAccuracy = reader.ReadI();
            info.Stats.PCritical = reader.ReadI();
            info.Stats.MAtk = reader.ReadI();
            info.Stats.MAtkSpd = reader.ReadI();
            reader.ReadI(); // p atk spd copy
            reader.ReadI();
            info.Stats.MDef = reader.ReadI();
            reader.ReadI();
            reader.ReadI();
        }

        if (LuceraRead.MaskBit(mask, 1, 0x40))
        {
            reader.ReadSh();
            for (int i = 0; i < 6; i++) reader.ReadSh();
        }

        if (LuceraRead.MaskBit(mask, 1, 0x20))
        {
            reader.ReadSh();
            PacketBlocks.ReadLocation(reader, info.Identity);
            reader.ReadI(); // vehicle
        }

        if (LuceraRead.MaskBit(mask, 1, 0x10))
        {
            reader.ReadSh();
            info.Stats.BaseRunSpeed = reader.ReadSh();
            info.Stats.BaseWalkingSpeed = reader.ReadSh();
            reader.ReadSh(); // swim run
            reader.ReadSh(); // swim walk
            reader.ReadSh(); // fly run
            reader.ReadSh(); // fly walk
            reader.ReadSh(); // fly run 2
            reader.ReadSh(); // fly walk 2
            info.Stats.Speed = info.Stats.BaseRunSpeed;
        }

        if (LuceraRead.MaskBit(mask, 1, 0x08))
        {
            reader.ReadSh();
            double moveMod = reader.ReadD();
            double atkMod = reader.ReadD();
            info.Stats.RunRealSpeed = info.Stats.BaseRunSpeed * (float)moveMod;
            info.Stats.WalkRealSpeed = info.Stats.BaseWalkingSpeed * (float)moveMod;
            info.Stats.PAtkRealSpeed = info.Stats.PAtkSpd * (float)atkMod;
        }

        if (LuceraRead.MaskBit(mask, 1, 0x04))
        {
            reader.ReadSh();
            PacketBlocks.ReadCollision(reader, info.Appearance);
        }

        if (LuceraRead.MaskBit(mask, 1, 0x02))
        {
            reader.ReadSh();
            reader.ReadB();
            reader.ReadSh();
        }

        if (LuceraRead.MaskBit(mask, 1, 0x01))
        {
            reader.ReadSh();
            info.Identity.Title = LuceraRead.ReadSizedString(reader);
            reader.ReadSh(); // pledge type
            info.Identity.ClanId = reader.ReadI();
            reader.ReadI(); // clan crest large
            reader.ReadI(); // clan crest
            reader.ReadI(); // clan privileges
            reader.ReadB(); // leader
            reader.ReadI(); // ally
            reader.ReadI(); // ally crest
            reader.ReadB(); // party room leader
        }

        if (LuceraRead.MaskBit(mask, 2, 0x80))
        {
            reader.ReadSh();
            reader.ReadB(); // pvp flag
            info.Stats.Karma = reader.ReadI();
            reader.ReadB(); // noble
            reader.ReadB(); // hero
            reader.ReadB(); // pledge class
            info.Stats.PkKills = reader.ReadI();
            info.Stats.PvpKills = reader.ReadI();
            reader.ReadSh();
            reader.ReadSh();
        }

        if (LuceraRead.MaskBit(mask, 2, 0x40))
        {
            reader.ReadSh();
            reader.ReadI(); // vitality
            reader.ReadB();
            reader.ReadI(); // fame
            reader.ReadI(); // raid points
        }

        if (LuceraRead.MaskBit(mask, 2, 0x20))
        {
            reader.ReadSh();
            reader.ReadB();
            reader.ReadB();
            reader.ReadB();
            reader.ReadI();
            reader.ReadB();
            reader.ReadB();
            reader.ReadB();
        }

        if (LuceraRead.MaskBit(mask, 2, 0x10))
        {
            reader.ReadSh();
            reader.ReadB(); // sitting
            info.Identity.IsRunning = reader.ReadB() == 1;
        }

        if (LuceraRead.MaskBit(mask, 2, 0x08))
        {
            reader.ReadSh();
            reader.ReadI(); // name color
            reader.ReadI(); // title color
        }

        if (LuceraRead.MaskBit(mask, 2, 0x04))
        {
            reader.ReadSh();
            reader.ReadSh();
            reader.ReadSh();
            reader.ReadSh();
            reader.ReadB();
        }

        if (LuceraRead.MaskBit(mask, 2, 0x02))
        {
            reader.ReadSh();
            reader.ReadI();
            reader.ReadSh();
            reader.ReadB();
        }

        if (LuceraRead.MaskBit(mask, 2, 0x01))
        {
            reader.ReadSh();
            for (int i = 0; i < 6; i++) reader.ReadI();
        }

        return new UserInfoDto(info);
    
    }
}
