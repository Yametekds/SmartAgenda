using SmartAgenda.Models;
using SmartAgenda.Services.Parser;

namespace SmartAgenda.Services;

/// <summary>
/// Convierte texto en español o inglés, escrito o dictado, en uno o varios eventos. El texto y la
/// voz pasan por aquí; lo propio de cada idioma está en <see cref="ReglasIdioma"/>.
/// </summary>
public sealed class ParserLenguajeNaturalService
{
    /// <param name="entrada">Texto que describe uno o varios eventos.</param>
    /// <param name="idioma">Idioma de la entrada.</param>
    /// <param name="hoy">Referencia para "hoy", "mañana", etc. Por defecto, la fecha actual.</param>
#pragma warning disable CA1822 // Se inyecta como servicio.
    public List<EventoPropuesto> ParsearMultiple(string entrada, Idioma idioma = Idioma.Es, DateOnly? hoy = null)
#pragma warning restore CA1822
    {
        var reglas = idioma == Idioma.En ? ReglasIdioma.Ingles : ReglasIdioma.Espanol;
        var fechaHoy = hoy ?? DateOnly.FromDateTime(DateTime.Now);
        var contexto = new ContextoEntrada(fechaHoy.Year);
        var eventos = new List<EventoPropuesto>();

        foreach (var clausula in reglas.DividirEnClausulas(entrada))
        {
            if (reglas.ParsearClausula(clausula, fechaHoy, contexto) is { } evento)
            {
                eventos.Add(evento);
                contexto.Fecha = evento.Fecha;
            }
        }

        // Un día de la semana suelto ("el jueves") se da por bueno si es el único evento; con
        // varios eventos se pide confirmación. Un número suelto sin respaldo siempre la pide.
        if (eventos is [{ PermiteSupresionSiUnico: true } unico])
        {
            unico.EsAmbiguo = false;
            unico.MotivoAmbiguedad = null;
        }

        return eventos;
    }
}
