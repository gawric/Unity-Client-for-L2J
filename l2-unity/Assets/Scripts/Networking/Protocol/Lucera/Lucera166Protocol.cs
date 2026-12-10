using System;

/// <summary>
/// Арбитр Lucera Classic 166. Расшифровывает пакет и отдаёт его читателю
/// из ChronicleGameRegistry этой хроники. Порядок байт живёт в классах IChronicleGameReader.
/// Логин остаётся на InterludeProtocol. Исходящие пакеты собирает LuceraWire.
/// </summary>
public sealed class Lucera166Protocol : IProtocol
{
    private readonly InterludeProtocol _loginProtocol;
    private readonly object _gameCryptLock = new object();
    private L2_login.GameCrypt _gameCrypt;

    public Lucera166Protocol(
        IIncomingPacketAutoRegistry packets,
        IOutgoingPacketAutoRegistry outgoing)
    {
        _loginProtocol = new InterludeProtocol(packets, outgoing);
    }

    public int ProtocolVersion
    {
        get { return 166; }
    }

    public IOutgoingPacket EncodeLogin(INetworkCommand command)
    {
        return _loginProtocol.EncodeLogin(command);
    }

    public bool TryParseLogin(byte[] raw, bool init, bool cryptEnabled, out INetworkModel model)
    {
        return _loginProtocol.TryParseLogin(raw, init, cryptEnabled, out model);
    }

    public void SetLoginBlowfishKey(byte[] key)
    {
        _loginProtocol.SetLoginBlowfishKey(key);
    }

    public IOutgoingPacket EncodeGame(INetworkCommand command, bool encrypt)
    {
        byte[] data;
        if (command is ProtocolVersionCommand protocol)
        {
            data = LuceraWire.ProtocolVersion(protocol.Protocol);
        }
        else if (command is AuthLoginCommand auth)
        {
            data = LuceraWire.AuthLogin(auth);
        }
        else if (command is CharacterSelectCommand select)
        {
            data = LuceraWire.CharacterSelected(select.Slot);
        }
        else if (command is CharacterDeleteCommand delete)
        {
            data = LuceraWire.CharacterDelete(delete.Slot);
        }
        else if (command is CharacterCreateCommand create)
        {
            PlayerTemplates template = ResolveTemplate(create);
            data = LuceraWire.CharacterCreate(
                create.Name,
                ResolveRace(create.RaceName),
                create.Sex == "Female" ? 1 : 0,
                template._classId,
                template.Base_str,
                template.Base_dex,
                template.Base_con,
                template.Base_int,
                template.Base_wit,
                template.Base_men,
                ParseAppearance(create.HairStyle),
                ParseAppearance(create.HairColor),
                ParseAppearance(create.Face));
        }
        else if (command is NewCharacterCommand)
        {
            data = LuceraWire.NoPayload(0x13);
        }
        else if (command is EnterWorldCommand)
        {
            data = LuceraWire.NoPayload(0x11);
        }
        else if (command is AppearingCommand)
        {
            data = LuceraWire.NoPayload(0x3A);
        }
        else if (command is RequestSay2Command say)
        {
            data = LuceraWire.Say2(say.Message, say.Data != null ? say.Data.Type : 0, say.TargetName);
        }
        else if (command is MoveToCommand move)
        {
            UnityEngine.Vector3 from = VectorUtils.ConvertPosUnityToL2j(move.From);
            UnityEngine.Vector3 to = VectorUtils.ConvertPosUnityToL2j(move.To);
            data = LuceraWire.MoveTo(
                (int)System.Math.Round(to.x), (int)System.Math.Round(to.y), (int)System.Math.Round(to.z),
                (int)System.Math.Round(from.x), (int)System.Math.Round(from.y), (int)System.Math.Round(from.z));
        }
        else if (command is UseItemCommand useItem)
        {
            data = LuceraWire.UseItem(useItem.ObjectId, useItem.CtrlPressed);
        }
        else if (command is ClickActionCommand click)
        {
            data = LuceraWire.Action(click.ObjectId, click.OriginX, click.OriginY, click.OriginZ, (byte)click.ActionId);
        }
        else if (command is RequestMagicSkillUseCommand skill)
        {
            data = LuceraWire.MagicSkillUse(skill.SkillId, skill.CtrlPressed, skill.ShiftPressed);
        }
        else if (command is RequestBypassToServerCommand bypass)
        {
            data = LuceraWire.Bypass(bypass.Bypass);
        }
        else if (command is RequestTargetCanceldCommand)
        {
            data = LuceraWire.TargetCancel(0);
        }
        else if (command is RequestRestartPointCommand)
        {
            data = LuceraWire.RestartPoint(0);
        }
        else if (command is RequestSkillCoolTimeCommand)
        {
            data = LuceraWire.SkillCoolTime();
        }
        else if (command is RequestShowBoardCommand)
        {
            data = LuceraWire.ShowBoard(0);
        }
        else if (command is AnswerTradeRequestCommand answerTrade)
        {
            data = LuceraWire.AnswerTrade(answerTrade.Response);
        }
        else if (command is AddTradeItemCommand addTrade)
        {
            data = LuceraWire.AddTradeItem(addTrade.Trade, addTrade.ObjectId, addTrade.Count);
        }
        else if (command is RequestAnswerJoinPartyCommand answerParty)
        {
            data = LuceraWire.AnswerJoinParty(answerParty.Response);
        }
        else if (command is MultiSellChooseCommand multiSell)
        {
            data = LuceraWire.MultiSellChoose(multiSell.ListId, multiSell.EntryId, multiSell.Amount);
        }
        else if (command is RequestDestroyItemCommand destroy)
        {
            data = LuceraWire.DestroyItem(destroy.ObjectId, destroy.Count);
        }
        else if (command is RequestEnchantItemCommand enchant)
        {
            data = LuceraWire.EnchantItem(enchant.ObjectId);
        }
        else if (command is ValidatePositionCommand validate)
        {
            UnityEngine.Vector3 pos = VectorUtils.ConvertPosUnityToL2j(
                new UnityEngine.Vector3(validate.X, validate.Y, validate.Z));
            data = LuceraWire.Ints(0x59,
                (int)System.Math.Round(pos.x), (int)System.Math.Round(pos.y),
                (int)System.Math.Round(pos.z), validate.Heading, 0); // + D vehículo (ValidatePosition.java)
        }
        else if (command is RequestShortCutRegCommand shortcutReg)
        {
            data = LuceraWire.Ints(0x3D, shortcutReg.TypeId, shortcutReg.WorldSlot, shortcutReg.Id, shortcutReg.Level, 0); // + D (RequestShortCutReg.java)
        }
        else if (command is RequestShortCutDelCommand shortcutDel)
        {
            data = LuceraWire.Ints(0x3F, shortcutDel.WorldSlot);
        }
        else if (command is RequestQuestAbortCommand questAbort)
        {
            data = LuceraWire.Ints(0x63, questAbort.QuestId);
        }
        else if (command is RequestPledgeInfoCommand pledgeInfo)
        {
            data = LuceraWire.Ints(0x65, pledgeInfo.ClanId);
        }
        else if (command is RequestJoinPledgeCommand joinPledge)
        {
            data = LuceraWire.Ints(0x26, joinPledge.ObjectId, 0); // + D pledgeType (RequestJoinPledge.java)
        }
        else if (command is RequestOustPledgeMemberCommand oust)
        {
            data = LuceraWire.StringInts(0x29, oust.MemberName);
        }
        else if (command is RequestGiveNickNameCommand nick)
        {
            data = LuceraWire.NickName(nick.MemberName, nick.Title);
        }
        else if (command is RequestPledgePowerCommand pledgePower)
        {
            data = pledgePower.Action == 2
                ? LuceraWire.Ints(0xCC, pledgePower.Rank, pledgePower.Action, pledgePower.Privs)
                : LuceraWire.Ints(0xCC, pledgePower.Rank, pledgePower.Action); // RequestPledgePower.java
        }
        else if (command is RequestAcquireSkillCommand acquireSkill)
        {
            data = LuceraWire.Ints(0x7C, acquireSkill.SkillId, acquireSkill.SkillLevel, acquireSkill.SkillType);
        }
        else if (command is RequestAcquireSkillInfoCommand acquireInfo)
        {
            data = LuceraWire.Ints(0x73, acquireInfo.SkillId, acquireInfo.SkillLevel, acquireInfo.SkillType);
        }
        else if (command is RequestDropItemCommand drop)
        {
            data = LuceraWire.DropItem(drop.ObjectId, drop.Count, drop.X, drop.Y, drop.Z);
        }
        else if (command is RequestRecipeBookOpenCommand recipeBook)
        {
            data = LuceraWire.Ints(0xB5, recipeBook.IsDwarven);
        }
        else if (command is RequestRecipeItemMakeInfoCommand recipeInfo)
        {
            data = LuceraWire.Ints(0xB7, recipeInfo.RecipeId);
        }
        else if (command is RequestRecipeItemMakeSelfCommand recipeSelf)
        {
            data = LuceraWire.Ints(0xB8, recipeSelf.RecipeId);
        }
        else
        {
            throw new NotSupportedException(
                "Lucera 166: comando de juego no implementado: " + command.GetType().Name);
        }

        if (encrypt && _gameCrypt != null)
        {
            lock (_gameCryptLock)
            {
                _gameCrypt.Encrypt(data, 0, data.Length);
            }
        }

        return new LuceraRawOutgoing(data);
    }

    public bool TryParseGame(byte[] raw, bool cryptEnabled, out INetworkModel model)
    {
        model = null;
        if (raw == null || raw.Length == 0)
        {
            return false;
        }

        if (cryptEnabled)
        {
            lock (_gameCryptLock)
            {
                if (_gameCrypt == null)
                {
                    return false;
                }

                _gameCrypt.Decrypt(raw, 0, raw.Length);
            }
        }

        PacketReader reader = new PacketReader(raw);
        bool parsed = ChronicleGameRegistry.For(ChronicleProtocol.LuceraClassic166)
            .TryRead(raw[0], reader, out model);
        if (parsed && reader.Remaining != 0)
        {
            // Diagnóstico: el layout leído no coincide con el del server (Lucera 166).
            UnityEngine.Debug.LogWarning("[Lucera] paquete 0x" + raw[0].ToString("X2") + " (" +
                (model != null ? model.GetType().Name : "?") + "): sobran " + reader.Remaining +
                " de " + (raw.Length - 1) + " bytes");
        }

        return parsed;
    }


    public void SetGameCryptKey(byte[] key)
    {
        lock (_gameCryptLock)
        {
            _gameCrypt = new L2_login.GameCrypt();
            _gameCrypt.SetKey(key);
        }
    }





    private static int ResolveRace(string raceName)
    {
        switch (raceName)
        {
            case "Elf": return (int)CharacterRace.Elf;
            case "Dark Elf": return (int)CharacterRace.DarkElf;
            case "Orc": return (int)CharacterRace.Orc;
            case "Dwarf": return (int)CharacterRace.Dwarf;
            case "Human":
            default: return (int)CharacterRace.Human;
        }
    }

    private static PlayerTemplates ResolveTemplate(CharacterCreateCommand command)
    {
        if (command.Templates == null || command.Templates.Count == 0)
        {
            throw new NotSupportedException(
                "Lucera 166: CharacterCreate sin plantillas de NewCharacterSuccess.");
        }

        int race = ResolveRace(command.RaceName);
        bool wantMage = command.ClassName == "Mystic";
        for (int i = 0; i < command.Templates.Count; i++)
        {
            PlayerTemplates template = command.Templates[i];
            if (template.Race == race && MapClassId.IsMage(template._classId) == wantMage)
            {
                return template;
            }
        }

        for (int i = 0; i < command.Templates.Count; i++)
        {
            if (command.Templates[i].Race == race)
            {
                return command.Templates[i];
            }
        }

        throw new NotSupportedException(
            "Lucera 166: no hay clase para race=" + command.RaceName + " class=" + command.ClassName);
    }

    private static int ParseAppearance(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return 0;
        }

        int typeIndex = value.IndexOf("Type ", StringComparison.Ordinal);
        if (typeIndex >= 0 && value.Length > typeIndex + 5)
        {
            return value[typeIndex + 5] - 'A';
        }

        int parsed;
        return int.TryParse(value, out parsed) ? parsed : 0;
    }
}
