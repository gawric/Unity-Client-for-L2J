/// <summary>
/// Куски пакета, у которых ширина и порядок байт совпадают у хроник.
/// Вызывается и из ReadFrom ACIS, и из читателя Lucera.
/// Блок с другой шириной (int против short) сюда не входит.
/// </summary>
public static class PacketBlocks
{
    public static void ReadLocation(PacketReader reader, EntityIdentity identity)
    {
        int x = reader.ReadI();
        int y = reader.ReadI();
        int z = reader.ReadI();
        identity.SetL2jPos(x, y, z);
    }

    public static void ReadCollision(PacketReader reader, PlayerAppearance appearance)
    {
        appearance.CollisionRadius = (float)reader.ReadD();
        appearance.CollisionHeight = (float)reader.ReadD();
    }

    public static void ReadHairFace(PacketReader reader, PlayerAppearance appearance)
    {
        appearance.HairStyle = reader.ReadI();
        appearance.HairColor = reader.ReadI();
        appearance.Face = reader.ReadI();
    }

    public static int[] ReadCubicIds(PacketReader reader)
    {
        int count = reader.ReadSh();
        int[] ids = new int[count];
        for (int i = 0; i < count; i++)
        {
            ids[i] = reader.ReadSh();
        }

        return ids;
    }
}
