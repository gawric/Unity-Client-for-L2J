using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x33)]
public sealed class LuceraAttackReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        int attacker = reader.ReadI();
        int target = reader.ReadI();
        reader.ReadI(); // F2
        int damage = reader.ReadI();
        int flags = reader.ReadI();
        reader.ReadI(); // soulshot
        int x = reader.ReadI();
        int y = reader.ReadI();
        int z = reader.ReadI();
        int extra = reader.ReadSh();
        UnityEngine.Vector3 attackerPos = VectorUtils.ConvertPosToUnity(new UnityEngine.Vector3(x, y, z));
        Hit[] hits = new Hit[extra + 1];
        hits[0] = new Hit(target, damage, flags);
        for (int i = 0; i < extra; i++)
        {
            int hitTarget = reader.ReadI();
            int hitDamage = reader.ReadI();
            int hitFlags = reader.ReadI();
            reader.ReadI(); // soulshot
            hits[i + 1] = new Hit(hitTarget, hitDamage, hitFlags);
        }

        int tx = reader.ReadI();
        int ty = reader.ReadI();
        int tz = reader.ReadI();
        return new AttackDto(
            attacker, target, damage, flags, attackerPos,
            VectorUtils.ConvertPosToUnity(new UnityEngine.Vector3(tx, ty, tz)), hits);
    
    }
}
