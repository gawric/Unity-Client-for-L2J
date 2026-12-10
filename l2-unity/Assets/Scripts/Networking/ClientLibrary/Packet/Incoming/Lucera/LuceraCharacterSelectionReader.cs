using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x09)]
public sealed class LuceraCharacterSelectionReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        int count = reader.ReadI();
        reader.ReadI(); // n3
        reader.ReadB(); // n22
        reader.ReadB(); // unk1
        reader.ReadI(); // serverType
        reader.ReadB();
        reader.ReadB();

        CharSelectionInfoDto dto = new CharSelectionInfoDto();
        for (int i = 0; i < count; i++)
        {
            CharSelectInfoPackage character = new CharSelectInfoPackage();
            character.Slot = i;
            character.Name = reader.ReadOtherS();
            character.ObjId = reader.ReadI();
            character.Account = reader.ReadOtherS();
            character.AccountId = reader.ReadI();
            character.ClanId = reader.ReadI();
            character.BuildLvl = reader.ReadI();
            character.Sex = reader.ReadI();
            character.Race = reader.ReadI();
            int baseClass = reader.ReadI();
            character.ClassId = baseClass;
            reader.ReadI(); // active
            reader.ReadI(); // x
            reader.ReadI(); // y
            reader.ReadI(); // z
            character.Hp = reader.ReadD();
            character.Mp = reader.ReadD();
            reader.ReadLOther(); // sp
            reader.ReadLOther(); // exp
            reader.ReadD(); // exp percent
            character.Lvl = reader.ReadI();
            character.Karma = reader.ReadI();
            reader.ReadI(); // pk
            reader.ReadI(); // pvp
            for (int pad = 0; pad < 9; pad++) reader.ReadI();
            for (int slot = 0; slot < 60; slot++) reader.ReadI();
            for (int slot = 0; slot < 9; slot++) reader.ReadI();
            for (int enchant = 0; enchant < 5; enchant++) reader.ReadSh();
            reader.ReadI(); // paperdoll item id
            character.HairColor = reader.ReadI();
            character.Face = reader.ReadI();
            character.MaxHp = reader.ReadD();
            character.MaxMp = reader.ReadD();
            reader.ReadI(); // access
            reader.ReadI(); // class id 2
            int selected = reader.ReadI();
            reader.ReadB();
            reader.ReadI();
            reader.ReadI();
            reader.ReadI();
            reader.ReadI();
            reader.ReadI();
            reader.ReadI();
            reader.ReadI();
            reader.ReadD();
            reader.ReadD();
            reader.ReadI();
            reader.ReadI();
            reader.ReadI();
            reader.ReadI();
            reader.ReadB();
            reader.ReadB();
            reader.ReadB();

            character.Selected = selected == 1;
            CharacterRace race = MapClassId.GetCharacterRace(character.ClassId);
            bool isMage = MapClassId.IsMage(character.ClassId);
            character.CharacterRaceAnimation =
                CharacterRaceAnimationParser.ParseRace(race, (byte)character.Sex, isMage);
            dto.Characters.Add(character);
            if (character.Selected)
            {
                dto.SelectedSlotId = i;
            }
        }

        return dto;
    
    }
}
