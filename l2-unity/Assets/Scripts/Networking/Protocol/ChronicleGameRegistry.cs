using System;
using System.Collections.Generic;
using System.Reflection;

/// <summary>
/// Карта опкодов одной хроники. Класс общий, карты у хроник разные:
/// <see cref="For"/> возвращает реестр только этой хроники.
/// </summary>
public sealed class ChronicleGameRegistry
{
    private static readonly object Gate = new object();
    private static readonly ChronicleGameRegistry Empty = new ChronicleGameRegistry();
    private static Dictionary<ChronicleProtocol, ChronicleGameRegistry> _all;

    private readonly Dictionary<byte, IChronicleGameReader> _byOpcode =
        new Dictionary<byte, IChronicleGameReader>();

    private ChronicleGameRegistry()
    {
    }

    public static ChronicleGameRegistry For(ChronicleProtocol protocol)
    {
        Dictionary<ChronicleProtocol, ChronicleGameRegistry> all = _all;
        if (all == null)
        {
            lock (Gate)
            {
                if (_all == null)
                {
                    _all = Build();
                }

                all = _all;
            }
        }

        ChronicleGameRegistry found;
        if (!all.TryGetValue(protocol, out found))
        {
            return Empty;
        }

        return found;
    }

    public bool TryRead(byte opcode, PacketReader reader, out INetworkModel model)
    {
        model = null;
        IChronicleGameReader found;
        if (!_byOpcode.TryGetValue(opcode, out found))
        {
            return false;
        }

        model = found.Read(reader);
        return model != null;
    }

    private static Dictionary<ChronicleProtocol, ChronicleGameRegistry> Build()
    {
        var all = new Dictionary<ChronicleProtocol, ChronicleGameRegistry>();
        Type[] types;
        try
        {
            types = typeof(ChronicleGameRegistry).Assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            types = ex.Types;
        }

        for (int i = 0; i < types.Length; i++)
        {
            Type type = types[i];
            if (type == null || type.IsAbstract || !typeof(IChronicleGameReader).IsAssignableFrom(type))
            {
                continue;
            }

            object[] attrs = type.GetCustomAttributes(typeof(ChronicleGamePacketAttribute), false);
            if (attrs.Length == 0)
            {
                continue;
            }

            ChronicleGamePacketAttribute attr = (ChronicleGamePacketAttribute)attrs[0];
            ChronicleGameRegistry registry;
            if (!all.TryGetValue(attr.Protocol, out registry))
            {
                registry = new ChronicleGameRegistry();
                all[attr.Protocol] = registry;
            }

            if (registry._byOpcode.ContainsKey(attr.Opcode))
            {
                throw new InvalidOperationException(
                    "Duplicate opcode 0x" + attr.Opcode.ToString("X2") + " for " + attr.Protocol);
            }

            registry._byOpcode[attr.Opcode] = (IChronicleGameReader)Activator.CreateInstance(type);
        }

        return all;
    }
}
