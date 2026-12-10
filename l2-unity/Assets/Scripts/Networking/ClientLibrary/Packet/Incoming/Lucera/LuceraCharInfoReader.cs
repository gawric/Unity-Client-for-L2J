using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x31)]
public sealed class LuceraCharInfoReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        CharInfoDto dto = new CharInfoDto();
        reader.ReadB(); // unk0
        PacketBlocks.ReadLocation(reader, dto.Identity);
        reader.ReadI(); // boat object id
        dto.Identity.Id = reader.ReadI();
        dto.Identity.Name = reader.ReadOtherS();
        int race = reader.ReadSh();
        int packetRace = race;
        dto.Appearance.Race = (int)MapClassId.GetRace(race);
        dto.Appearance.Sex = reader.ReadB();
        int classId = reader.ReadI();
        int packetClassFirst = classId;
        int packetClassSecond = classId;
        dto.Appearance.BaseClass = classId;
        dto.Identity.PlayerClass = classId;

        for (int i = 0; i < 12; i++) reader.ReadI();
        for (int i = 0; i < 3; i++)
        {
            reader.ReadI();
            reader.ReadI();
        }
        reader.ReadB(); // armor set enchant
        for (int i = 0; i < 9; i++) reader.ReadI();

        reader.ReadB(); // pvp
        dto.Stats.Karma = reader.ReadI();
        dto.Stats.MAtkSpd = reader.ReadI();
        dto.Stats.PAtkSpd = reader.ReadI();
        dto.Stats.BaseRunSpeed = reader.ReadSh();
        dto.Stats.BaseWalkingSpeed = reader.ReadSh();
        reader.ReadSh();
        reader.ReadSh();
        reader.ReadSh();
        reader.ReadSh();
        reader.ReadSh();
        reader.ReadSh();
        dto.Stats.Speed = dto.Stats.BaseRunSpeed;
        double moveMod = reader.ReadD();
        reader.ReadD(); // attack speed multiplier
        dto.Stats.RunRealSpeed = dto.Stats.BaseRunSpeed * (float)moveMod;
        dto.Stats.WalkRealSpeed = dto.Stats.BaseWalkingSpeed * (float)moveMod;
        PacketBlocks.ReadCollision(reader, dto.Appearance);
        PacketBlocks.ReadHairFace(reader, dto.Appearance);
        dto.Identity.Title = reader.ReadOtherS();
        dto.Identity.ClanId = reader.ReadI();
        reader.ReadI(); // clan crest
        reader.ReadI(); // ally
        reader.ReadI(); // ally crest
        reader.ReadB(); // sitting
        dto.Identity.IsRunning = reader.ReadB() == 1;
        dto.Appearance.Running = dto.Identity.IsRunning;
        reader.ReadB(); // combat
        bool alikeDead = reader.ReadB() == 1;
        reader.ReadB(); // store
        byte mount = reader.ReadB();
        reader.ReadB(); // private store
        dto.Stats.Cubics = PacketBlocks.ReadCubicIds(reader);
        reader.ReadB(); // party leader
        reader.ReadB(); // flying
        reader.ReadSh(); // recom
        reader.ReadI(); // mount npc
        int class2 = reader.ReadI();
        packetClassSecond = class2;
        reader.ReadI();
        reader.ReadB();
        reader.ReadB();
        reader.ReadI();
        reader.ReadB();
        reader.ReadB();
        reader.ReadB();
        reader.ReadI();
        reader.ReadI();
        reader.ReadI();
        reader.ReadI();
        reader.ReadI();
        reader.ReadB();
        reader.ReadSh();
        reader.ReadI();
        reader.ReadB();
        reader.ReadI();
        reader.ReadI();
        reader.ReadI();
        reader.ReadB();
        dto.Status.Cp = reader.ReadI();
        dto.Stats.MaxHp = reader.ReadI();
        dto.Status.SetHp(reader.ReadI());
        dto.Stats.MaxMp = reader.ReadI();
        dto.Status.SetMp(reader.ReadI());
        reader.ReadB();
        int extra = reader.ReadI();
        for (int i = 0; i < extra; i++) reader.ReadSh();
        reader.ReadB();
        reader.ReadB();
        reader.ReadB();

        dto.PacketRace = packetRace;
        dto.PacketClassFirst = packetClassFirst;
        dto.PacketClassSecond = packetClassSecond;
        dto.AlikeDead = alikeDead;
        dto.MountType = mount;
        return dto;
    
    }
}
