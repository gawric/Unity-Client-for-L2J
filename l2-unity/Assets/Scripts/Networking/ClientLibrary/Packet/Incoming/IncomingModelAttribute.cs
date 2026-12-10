using System;

/// <summary>
/// Регистрирует Apply по типу модели. Опкода Interlude у такого пакета нет.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class IncomingModelAttribute : Attribute
{
}
