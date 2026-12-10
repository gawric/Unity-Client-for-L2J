using System;

/// <summary>
/// Читатель одного входящего игрового пакета хроники.
/// Interlude сюда не входит: его пакеты ещё и применяют модель к миру.
/// </summary>
public interface IChronicleGameReader
{
    INetworkModel Read(PacketReader reader);
}

/// <summary>
/// Опкод пакета внутри одной хроники. Один и тот же байт может значить разное у разных хроник.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class ChronicleGamePacketAttribute : Attribute
{
    public ChronicleProtocol Protocol { get; }
    public byte Opcode { get; }

    public ChronicleGamePacketAttribute(ChronicleProtocol protocol, byte opcode)
    {
        Protocol = protocol;
        Opcode = opcode;
    }
}
