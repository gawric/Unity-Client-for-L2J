using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x1F)]
public sealed class LuceraActionFailedReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        reader.ReadI();
        return new ActionFailedDto();
    }
}

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x01)]
public sealed class LuceraReviveReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        return new ReviveDto { ObjectId = reader.ReadI() };
    }
}

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0xB7)]
public sealed class LuceraPetDeleteReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        reader.ReadI();
        return new DeleteObjectDto { ObjectId = reader.ReadI() };
    }
}

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0xA6)]
public sealed class LuceraTutorialShowHtmlReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        reader.ReadI();
        return new TutorialShowHtmlDto(reader.ReadOtherS());
    }
}

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x1C)]
public sealed class LuceraTradeDoneReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        reader.ReadI();
        return new TradeDoneIncomingDto();
    }
}

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x08)]
public sealed class LuceraDeleteObjectReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        DeleteObjectDto dto = new DeleteObjectDto();
        dto.ObjectId = reader.ReadI();
        reader.ReadI();
        return dto;
    }
}

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x0F)]
public sealed class LuceraCharacterCreateSuccessReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        return new CharCreateOkDto(reader.ReadI() == 1);
    }
}

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x10)]
public sealed class LuceraCharacterCreateFailReader : IChronicleGameReader
{
    public INetworkModel Read(PacketReader reader)
    {
        return new CharCreateFailDto(reader.ReadI());
    }
}
