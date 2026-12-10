using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x0B)]
public sealed class LuceraCharSelectedReader : IChronicleGameReader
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

        info.Identity.Owned = true;
        info.Identity.Name = reader.ReadOtherS();
        info.Identity.Id = reader.ReadI();
        info.Identity.Title = reader.ReadOtherS();
        reader.ReadI(); // session id
        info.Identity.ClanId = reader.ReadI();
        reader.ReadI(); // unk
        int sex = reader.ReadI();
        int race = reader.ReadI();
        int classId = reader.ReadI();
        reader.ReadI(); // active
        int x = reader.ReadI();
        int y = reader.ReadI();
        int z = reader.ReadI();
        info.Identity.PlayerClass = classId;
        info.Identity.SetL2jPos(x, y, z);
        info.Appearance.Sex = sex;
        info.Appearance.Race = race;
        info.Appearance.BaseClass = classId;

        info.Status.SetHp(reader.ReadD());
        info.Status.SetMp(reader.ReadD());
        long sp = reader.ReadLOther();
        long exp = reader.ReadLOther();
        int level = reader.ReadI();
        int karma = reader.ReadI();
        int pkKills = reader.ReadI();
        info.Stats.Level = level;
        info.Stats.Exp = exp;
        info.Stats.Sp = sp;
        info.Stats.Karma = karma;
        info.Stats.PkKills = pkKills;
        info.Stats.MaxExp = LevelServer.GetExp(level + 1);
        info.Stats.Speed = 50;
        info.Stats.AttackRange = 5;
        info.Stats.PCritical = 5;
        info.Stats.MCritical = 5;

        reader.ReadI(); // game time
        reader.ReadI(); // unk
        reader.ReadI(); // class id 2
        reader.ReadB(16);
        for (int i = 0; i < 9; i++) reader.ReadI();
        reader.ReadB(28);
        reader.ReadI();

        return new CharSelectedDto(info);
    
    }
}
