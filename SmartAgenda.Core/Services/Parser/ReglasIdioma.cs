using System.Globalization;
using System.Text.RegularExpressions;

namespace SmartAgenda.Services.Parser;

/// <summary>
/// Vocabulario y patrones de un idioma, junto con el algoritmo que los usa. Cada idioma es una
/// instancia: <see cref="Espanol"/> e <see cref="Ingles"/>.
/// </summary>
internal sealed partial class ReglasIdioma
{
    public static readonly ReglasIdioma Espanol = CrearEspanol();
    public static readonly ReglasIdioma Ingles = CrearIngles();

    public required Dictionary<string, DayOfWeek> Dias { get; init; }
    public required Dictionary<string, int> Meses { get; init; }
    public required Dictionary<string, int> NumerosTexto { get; init; }
    public required string[] Muletillas { get; init; }
    public required string Conjuncion { get; init; }

    public required Regex RegexHora { get; init; }
    public required Regex RegexDuracion { get; init; }
    public required Regex RegexFechaExplicita { get; init; }
    public required Regex RegexPasadoManana { get; init; }
    public required Regex RegexDentroDeDias { get; init; }
    public required Regex RegexProximoDia { get; init; }
    public required Regex RegexEsteDia { get; init; }
    public required Regex RegexManana { get; init; }
    public required Regex RegexHoy { get; init; }
    public required Regex RegexDiaSemana { get; init; }
    public required Regex RegexMesSuelto { get; init; }
    public required Regex RegexSeparadorClausulas { get; init; }

    // Solo en español: el "mañana" de "de la mañana" no es la fecha de mañana.
    public Regex? RegexMananaEsMomentoDelDia { get; init; }

    // Solo en español: la "y" de "las 7 y media" no separa dos eventos.
    public Regex? RegexConjuncionDeHora { get; init; }

    public required string EventoSinTitulo { get; init; }
    public required string MotivoFechaHeredada { get; init; }
    public required string MotivoSinFechaExacta { get; init; }
    public required string MotivoRevisaDia { get; init; }
    public required string MotivoNumeroSueltoSinRespaldo { get; init; }
    public required string MotivoHoraAsumidaTarde { get; init; }

    public bool TryParseNumero(string texto, out int valor)
    {
        // Quita el sufijo ordinal inglés ("5th", "2nd").
        var limpio = Regex.Replace(texto.Trim(), @"(?<=\d)(st|nd|rd|th)$", "", RegexOptions.IgnoreCase);
        if (int.TryParse(limpio, NumberStyles.Integer, CultureInfo.InvariantCulture, out valor)) return true;
        return NumerosTexto.TryGetValue(texto.Trim(), out valor);
    }

    // Caracteres de control que no aparecen en un texto real. Protegen el punto de "a.m."/"p.m."
    // y la "y" de las horas mientras se divide la entrada.
    private const string MarcadorPunto = "\u0001";
    private const string MarcadorConjuncionHora = "\u0002";
    private static readonly Regex RegexPuntoInternoPeriodo = new(@"(?<=[ap])\.(?=\s?m)", RegexOptions.IgnoreCase);

    public List<string> DividirEnClausulas(string entrada)
    {
        // Whisper transcribe las pausas entre tareas como puntos, así que también se divide por
        // puntos, protegiendo antes el de "a.m."/"p.m.". El dictado casi nunca pone mayúsculas.
        var protegido = RegexPuntoInternoPeriodo.Replace(entrada.Trim(), MarcadorPunto);
        if (RegexConjuncionDeHora is not null)
        {
            protegido = RegexConjuncionDeHora.Replace(protegido, MarcadorConjuncionHora);
        }

        // La regex captura el separador, así que Split devuelve texto en las posiciones pares y el
        // separador que lo precede en las impares.
        var trozos = RegexSeparadorClausulas.Split(protegido)
            .Select(p => p.Replace(MarcadorPunto, ".").Replace(MarcadorConjuncionHora, Conjuncion))
            .ToList();

        var partes = new List<(string Texto, string? SeparadorPrevio)>();
        string? separadorPendiente = null;
        for (var i = 0; i < trozos.Count; i++)
        {
            if (i % 2 == 1)
            {
                separadorPendiente = trozos[i].Trim();
                continue;
            }

            var texto = trozos[i].Trim();
            if (texto.Length > 0) partes.Add((texto, partes.Count == 0 ? null : separadorPendiente));
            separadorPendiente = null;
        }

        if (partes.Count <= 1) return new List<string> { entrada.Trim() };

        var resultado = new List<string>();
        foreach (var (parte, separadorPrevio) in partes)
        {
            var esConjuncion = separadorPrevio is not null &&
                               string.Equals(separadorPrevio, Conjuncion.Trim(), StringComparison.OrdinalIgnoreCase);

            if (resultado.Count > 0 && !TieneSenalTemporal(parte))
            {
                // Sin fecha ni hora propias ("...mis padres y mi hermano") sigue el evento anterior.
                resultado[^1] = resultado[^1] + Conjuncion + parte;
            }
            else if (resultado.Count > 0 && esConjuncion && !TieneSenalTemporal(resultado[^1]))
            {
                // Y al revés: en "comida con mis padres y mi hermano mañana", lo anterior a la "y"
                // es el principio de este evento. Tras un punto o una coma es un evento aparte.
                resultado[^1] = resultado[^1] + Conjuncion + parte;
            }
            else
            {
                resultado.Add(parte);
            }
        }
        return resultado;
    }

    private bool TieneSenalTemporal(string texto) =>
        RegexDiaSemana.IsMatch(texto) || RegexHora.IsMatch(texto) || RegexMesSuelto.IsMatch(texto) ||
        RegexPasadoManana.IsMatch(texto) || RegexDentroDeDias.IsMatch(texto) ||
        RegexProximoDia.IsMatch(texto) || RegexEsteDia.IsMatch(texto) ||
        RegexManana.IsMatch(texto) || RegexHoy.IsMatch(texto);
}
