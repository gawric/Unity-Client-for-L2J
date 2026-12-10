using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0xB2)]
public sealed class LuceraPetInfoReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        NpcInfoDto dto = new NpcInfoDto();
        dto.Identity.SummonState = reader.ReadB(); // tipo de summon
        dto.Identity.Id = reader.ReadI();
        dto.Identity.NpcId = reader.ReadI() - 1000000;
        dto.Identity.Owned = true;
        dto.Identity.SetHideHp(dto.Identity.NpcId);
        int x = reader.ReadI();
        int y = reader.ReadI();
        int z = reader.ReadI();
        dto.Identity.SetL2jPos(x, y, z);
        float heading = reader.ReadI();
        dto.Identity.OrigHeading = VectorUtils.HeadingToUnityQuaternionForNpc(heading);
        dto.Identity.Heading = UnityEngine.Quaternion.Euler(0, dto.Identity.OrigHeading, 0);
        dto.Stats.MAtkSpd = reader.ReadI();
        dto.Stats.PAtkSpd = reader.ReadI();
        dto.Stats.BaseRunSpeed = reader.ReadSh();
        dto.Stats.BaseWalkingSpeed = reader.ReadSh();
        for (int i = 0; i < 6; i++) reader.ReadSh(); // swim / fl / fly
        float moveMultiplier = (float)reader.ReadD();
        reader.ReadD(); // atk speed multiplier
        dto.Stats.WalkRealSpeed = dto.Stats.BaseWalkingSpeed * moveMultiplier;
        dto.Stats.RunRealSpeed = dto.Stats.BaseRunSpeed * moveMultiplier;
        dto.Appearance.CollisionRadius = (float)reader.ReadD();
        dto.Appearance.CollisionHeight = (float)reader.ReadD();
        reader.ReadI(); // rhand
        reader.ReadI(); // chest
        reader.ReadI(); // lhand
        reader.ReadB(); // show spawn animation
        reader.ReadI(); // npc string name
        dto.Identity.IsRunning = true;
        dto.Identity.Name = reader.ReadOtherS();
        reader.ReadI(); // npc string title
        dto.Identity.Title = reader.ReadOtherS();
        reader.ReadB(); // pvp flag
        reader.ReadI(); // karma
        reader.ReadI(); // fed
        reader.ReadI(); // max fed
        int hp = reader.ReadI();
        dto.Stats.MaxHp = reader.ReadI();
        int mp = reader.ReadI();
        dto.Stats.MaxMp = reader.ReadI();
        dto.Status.SetHp(hp);
        dto.Status.SetMp(mp);
        reader.ReadLOther(); // sp
        dto.Stats.Level = reader.ReadB();
        reader.ReadLOther(); // exp
        reader.ReadLOther(); // exp this level
        reader.ReadLOther(); // exp next level
        for (int i = 0; i < 16; i++) reader.ReadI(); // peso, stats de combate, velocidades
        for (int i = 0; i < 4; i++) reader.ReadB(); // enchant effect, team, soulshots, spiritshots
        reader.ReadI(); // form
        reader.ReadI();
        reader.ReadB();
        reader.ReadB();
        int abnormal = reader.ReadSh();
        for (int i = 0; i < abnormal; i++) reader.ReadSh();
        reader.ReadB(); // state flags
        return dto;
    
    }
}
