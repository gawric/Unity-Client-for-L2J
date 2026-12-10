using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x48)]
public sealed class LuceraMagicSkillUseReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        reader.ReadI(); // unknown
        int caster = reader.ReadI();
        int target = reader.ReadI();
        int skillId = reader.ReadI();
        int skillLevel = reader.ReadI();
        int hitTime = reader.ReadI();
        reader.ReadI(); // unknown
        int reuse = reader.ReadI();
        int x = reader.ReadI();
        int y = reader.ReadI();
        int z = reader.ReadI();
        reader.ReadSh();
        reader.ReadSh();
        int targetX = reader.ReadI();
        int targetY = reader.ReadI();
        int targetZ = reader.ReadI();
        reader.ReadI();
        reader.ReadI();
        return new MagicSkillUseDto(
            caster, target, skillId, skillLevel, hitTime, reuse,
            VectorUtils.ConvertPosToUnity(new UnityEngine.Vector3(x, y, z)),
            VectorUtils.ConvertPosToUnity(new UnityEngine.Vector3(targetX, targetY, targetZ)));
    
    }
}
