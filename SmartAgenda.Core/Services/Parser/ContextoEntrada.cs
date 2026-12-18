namespace SmartAgenda.Services.Parser;

/// <summary>Lo que una cláusula deja dicho para las siguientes de la misma entrada.</summary>
internal sealed class ContextoEntrada(int año)
{
    public int Año { get; } = año;

    /// <summary>Último mes dicho de forma explícita.</summary>
    public int? Mes { get; set; }

    /// <summary>Fecha del último evento reconocido.</summary>
    public DateOnly? Fecha { get; set; }
}
