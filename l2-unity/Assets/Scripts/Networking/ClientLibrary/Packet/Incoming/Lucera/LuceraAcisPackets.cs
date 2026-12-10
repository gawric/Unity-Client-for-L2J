using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Пакет Lucera, у которого тело совпадает с ReadFrom ACIS.
/// skip — байты перед телом, trailing — байты после него.
/// </summary>
public abstract class LuceraAcisPacket<T> : IChronicleGameReader where T : class, IWireDto, new()
{
    private readonly int _skip;
    private readonly int _trailing;

    protected LuceraAcisPacket(int skip, int trailing)
    {
        _skip = skip;
        _trailing = trailing;
    }

    public INetworkModel Read(PacketReader reader)
    {
        if (_skip > 0)
        {
            reader.ReadB(_skip);
        }

        T dto = new T();
        dto.ReadFrom(reader);
        if (_trailing > 0)
        {
            reader.ReadB(_trailing);
        }

        return dto;
    }
}

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x2F)]
public sealed class LuceraMoveToLocationReader : LuceraAcisPacket<CharMoveToLocationDto>
{
    public LuceraMoveToLocationReader() : base(0, 0) { }
}

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x47)]
public sealed class LuceraStopMoveReader : LuceraAcisPacket<StopMoveDto>
{
    public LuceraStopMoveReader() : base(0, 0) { }
}

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x79)]
public sealed class LuceraValidateLocationReader : LuceraAcisPacket<ValidateLocationDto>
{
    public LuceraValidateLocationReader() : base(0, 0) { }
}

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x24)]
public sealed class LuceraTargetUnselectedReader : LuceraAcisPacket<TargetUnselectedDto>
{
    public LuceraTargetUnselectedReader() : base(0, 4) { }
}

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x22)]
public sealed class LuceraTeleportToLocationReader : LuceraAcisPacket<TeleportToLocationDto>
{
    public LuceraTeleportToLocationReader() : base(0, 0) { }
}

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x25)]
public sealed class LuceraAutoAttackStartReader : LuceraAcisPacket<AutoAttackStartDto>
{
    public LuceraAutoAttackStartReader() : base(0, 0) { }
}

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x26)]
public sealed class LuceraAutoAttackStopReader : LuceraAcisPacket<AutoAttackStopDto>
{
    public LuceraAutoAttackStopReader() : base(0, 0) { }
}

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x49)]
public sealed class LuceraMagicSkillCanceledReader : LuceraAcisPacket<MagicSkillCanceledDto>
{
    public LuceraMagicSkillCanceledReader() : base(0, 0) { }
}

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0xC8)]
public sealed class LuceraPackageToListReader : LuceraAcisPacket<PackageToListDto>
{
    public LuceraPackageToListReader() : base(0, 0) { }
}

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x7C)]
public sealed class LuceraChooseInventoryItemReader : LuceraAcisPacket<ChooseInventoryItemDto>
{
    public LuceraChooseInventoryItemReader() : base(0, 0) { }
}

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x2A)]
public sealed class LuceraManagePledgePowerReader : LuceraAcisPacket<ManagePledgePowerDto>
{
    public LuceraManagePledgePowerReader() : base(0, 0) { }
}

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0xDC)]
public sealed class LuceraRecipeBookItemListReader : LuceraAcisPacket<RecipeBookItemListDto>
{
    public LuceraRecipeBookItemListReader() : base(0, 0) { }
}

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0xDD)]
public sealed class LuceraRecipeItemMakeInfoReader : LuceraAcisPacket<RecipeItemMakeInfoDto>
{
    public LuceraRecipeItemMakeInfoReader() : base(0, 0) { }
}

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x87)]
public sealed class LuceraEnchantResultReader : LuceraAcisPacket<EnchantResultDto>
{
    public LuceraEnchantResultReader() : base(0, 28) { }
}

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x27)]
public sealed class LuceraSocialActionReader : LuceraAcisPacket<SocialActionDto>
{
    public LuceraSocialActionReader() : base(0, 0) { }
}

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x29)]
public sealed class LuceraChangeWaitTypeReader : LuceraAcisPacket<ChangeWaitTypeDto>
{
    public LuceraChangeWaitTypeReader() : base(0, 0) { }
}

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x6B)]
public sealed class LuceraSetupGaugeReader : LuceraAcisPacket<SetupGaugeDto>
{
    public LuceraSetupGaugeReader() : base(4, 0) { }
}

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x72)]
public sealed class LuceraMoveToPawnReader : LuceraAcisPacket<MoveToPawnDto>
{
    public LuceraMoveToPawnReader() : base(0, 12) { }
}

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x86)]
public sealed class LuceraQuestListReader : LuceraAcisPacket<QuestListDto>
{
    public LuceraQuestListReader() : base(0, 128) { }
}

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0xC7)]
public sealed class LuceraSkillCoolTimeReader : LuceraAcisPacket<SkillCoolTimeDto>
{
    public LuceraSkillCoolTimeReader() : base(0, 0) { }
}

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x19)]
public sealed class LuceraNpcHtmlMessageReader : LuceraAcisPacket<NpcHtmlMessageDto>
{
    public LuceraNpcHtmlMessageReader() : base(0, 0) { }
}

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x7B)]
public sealed class LuceraShowBoardReader : LuceraAcisPacket<ShowCBoardDto>
{
    public LuceraShowBoardReader() : base(0, 0) { }
}

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x39)]
public sealed class LuceraAskJoinPartyReader : LuceraAcisPacket<AskJoinPartyDto>
{
    public LuceraAskJoinPartyReader() : base(0, 0) { }
}

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x5D)]
public sealed class LuceraPledgeMemberDeleteReader : LuceraAcisPacket<PledgeShowMemberListDeleteDto>
{
    public LuceraPledgeMemberDeleteReader() : base(0, 0) { }
}

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0xCD)]
public sealed class LuceraPledgeStatusChangedReader : LuceraAcisPacket<PledgeStatusChangedDto>
{
    public LuceraPledgeStatusChangedReader() : base(0, 0) { }
}

[ChronicleGamePacket(ChronicleProtocol.LuceraClassic166, 0x88)]
public sealed class LuceraPledgeMemberDeleteAllReader : LuceraAcisPacket<PledgeShowMemberListDeleteAllDto>
{
    public LuceraPledgeMemberDeleteAllReader() : base(0, 0) { }
}

