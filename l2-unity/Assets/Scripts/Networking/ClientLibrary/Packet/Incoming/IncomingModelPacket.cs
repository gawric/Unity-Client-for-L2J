using System;

/// <summary>
/// Обновление мира для пакета, которого нет в Interlude.
/// Чтение байтов остаётся в IChronicleGameReader своей хроники.
/// </summary>
public abstract class IncomingModelPacket<TDto> : IIncomingPacketBinding where TDto : class, INetworkModel
{
    public Type ModelType
    {
        get { return typeof(TDto); }
    }

    public INetworkModel Parse(byte[] data)
    {
        return null;
    }

    public abstract void Apply(TDto dto);

    public void ApplyModel(INetworkModel model)
    {
        Apply((TDto)model);
    }
}
