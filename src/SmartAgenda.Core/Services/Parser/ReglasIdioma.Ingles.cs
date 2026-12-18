using System.Text.RegularExpressions;

namespace SmartAgenda.Services.Parser;

internal sealed partial class ReglasIdioma
{
    private static ReglasIdioma CrearIngles()
    {
        var dias = new Dictionary<string, DayOfWeek>(StringComparer.OrdinalIgnoreCase)
        {
            ["monday"] = DayOfWeek.Monday,
            ["tuesday"] = DayOfWeek.Tuesday,
            ["wednesday"] = DayOfWeek.Wednesday,
            ["thursday"] = DayOfWeek.Thursday,
            ["friday"] = DayOfWeek.Friday,
            ["saturday"] = DayOfWeek.Saturday,
            ["sunday"] = DayOfWeek.Sunday,
        };

        var meses = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["january"] = 1, ["february"] = 2, ["march"] = 3, ["april"] = 4, ["may"] = 5, ["june"] = 6,
            ["july"] = 7, ["august"] = 8, ["september"] = 9, ["october"] = 10,
            ["november"] = 11, ["december"] = 12,
        };

        // Cardinales (para horas, "in 2 days"...) y ordinales (para fechas: "the fifth", "March 3rd").
        var numeros = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["zero"] = 0, ["one"] = 1, ["two"] = 2, ["three"] = 3, ["four"] = 4, ["five"] = 5,
            ["six"] = 6, ["seven"] = 7, ["eight"] = 8, ["nine"] = 9, ["ten"] = 10,
            ["eleven"] = 11, ["twelve"] = 12, ["thirteen"] = 13, ["fourteen"] = 14, ["fifteen"] = 15,
            ["sixteen"] = 16, ["seventeen"] = 17, ["eighteen"] = 18, ["nineteen"] = 19, ["twenty"] = 20,
            ["twenty-one"] = 21, ["twenty-two"] = 22, ["twenty-three"] = 23, ["twenty-four"] = 24,
            ["twenty-five"] = 25, ["twenty-six"] = 26, ["twenty-seven"] = 27, ["twenty-eight"] = 28,
            ["twenty-nine"] = 29, ["thirty"] = 30,
            ["first"] = 1, ["second"] = 2, ["third"] = 3, ["fourth"] = 4, ["fifth"] = 5,
            ["sixth"] = 6, ["seventh"] = 7, ["eighth"] = 8, ["ninth"] = 9, ["tenth"] = 10,
            ["eleventh"] = 11, ["twelfth"] = 12, ["thirteenth"] = 13, ["fourteenth"] = 14, ["fifteenth"] = 15,
            ["sixteenth"] = 16, ["seventeenth"] = 17, ["eighteenth"] = 18, ["nineteenth"] = 19,
            ["twentieth"] = 20, ["twenty-first"] = 21, ["twenty-second"] = 22, ["twenty-third"] = 23,
            ["twenty-fourth"] = 24, ["twenty-fifth"] = 25, ["twenty-sixth"] = 26, ["twenty-seventh"] = 27,
            ["twenty-eighth"] = 28, ["twenty-ninth"] = 29, ["thirtieth"] = 30, ["thirty-first"] = 31,
        };

        var patronNumeroPalabra = string.Join("|", numeros.Keys.OrderByDescending(k => k.Length).Select(Regex.Escape));
        var patronMes = string.Join("|", meses.Keys.Select(Regex.Escape));
        // "may" suelto es casi siempre el verbo ("I may call Ana"), no el mes: solo cuenta como
        // mes cuando va pegado a un día ("May 5th", "the 5th of May"), que ya cubre RegexFechaExplicita.
        var patronMesSuelto = string.Join("|", meses.Keys.Where(k => k != "may").Select(Regex.Escape));
        var patronDia = @"\d{1,2}(?:st|nd|rd|th)?|" + patronNumeroPalabra;

        // am/pm tolerante a variaciones típicas del dictado por voz: con o sin puntos, con o sin
        // espacio entre letras ("p.m.", "p.m", "pm", "p m" son todas equivalentes).
        const string patronPeriodoDia = @"[ap]\.?\s?m\.?|in the morning|in the afternoon|in the evening|at night";

        return new ReglasIdioma
        {
            Dias = dias,
            Meses = meses,
            NumerosTexto = numeros,
            Conjuncion = " and ",
            Muletillas = new[]
            {
                "i have to", "i have", "i need to", "i need", "i must", "i want to", "i want",
                "i'm going to", "im going to", "remind me to", "remind me", "remember to", "remember",
                "then", "also", "too", "for", "the", "an", "a", "to", "that"
            },
            // La hora exige el prefijo "at" (igual que el español exige "la(s)") o un sufijo
            // am/pm/periodo del día: así nunca se confunde con el número de un día del mes.
            // También "half past seven", "quarter to eight", "ten past 7" (con o sin "at" delante).
            // "N to M" solo se acepta con "quarter" o "minutes", para no confundir "5 to 10 people".
            RegexHora = new Regex(
                $@"\b(?:at\s+)?(?:(?<frac>half|quarter)\s+(?:past|after|(?<menos>to|till|before))|(?<m>\d{{1,2}}|{patronNumeroPalabra})(?:\s+minutes?\s+(?:past|after|(?<menos>to|till|before))|\s+past))" +
                $@"\s+(?<h>\d{{1,2}}|{patronNumeroPalabra})(?:\s*o'?clock)?(?:\s*(?<periodo>{patronPeriodoDia}))?" +
                $@"|\bat\s+(?<h>\d{{1,2}}|{patronNumeroPalabra})(?::(?<m>\d{{2}}))?(?:\s*o'?clock)?(?:\s*(?<periodo>{patronPeriodoDia}))?" +
                $@"|\b(?<h>\d{{1,2}})(?::(?<m>\d{{2}}))?\s*(?<periodo>{patronPeriodoDia})\b",
                RegexOptions.IgnoreCase),
            RegexConjuncionDeHora = null, // en inglés los minutos no se unen con "and".
            RegexDuracion = new Regex(
                @"\bfor\s+(?<cantidad>\d+)\s*(?<unidad>hours?|hrs?|h|minutes?|mins?|min)\b",
                RegexOptions.IgnoreCase),
            // Dos órdenes posibles: "March 5th" (mes primero) y "the 5th of March" / "the 5th" (día primero).
            RegexFechaExplicita = new Regex(
                $@"\b(?:on\s+)?(?<mes>{patronMes})\s+(?:the\s+)?(?<dia>{patronDia})\b" +
                $@"|\b(?:on\s+)?(?:the\s+)?(?<dia>{patronDia})(?:\s+of\s+(?<mes>{patronMes}))?\b",
                RegexOptions.IgnoreCase),
            RegexPasadoManana = new Regex(@"\bday\s+after\s+tomorrow\b", RegexOptions.IgnoreCase),
            RegexDentroDeDias = new Regex(
                $@"\bin\s+(?<n>\d+|{patronNumeroPalabra})\s+days?\b", RegexOptions.IgnoreCase),
            RegexProximoDia = new Regex(
                @"\b(?:the\s+)?next\s+(?<dia>monday|tuesday|wednesday|thursday|friday|saturday|sunday)\b",
                RegexOptions.IgnoreCase),
            RegexEsteDia = new Regex(
                @"\bthis\s+(?<dia>monday|tuesday|wednesday|thursday|friday|saturday|sunday)\b",
                RegexOptions.IgnoreCase),
            RegexManana = new Regex(@"\btomorrow\b", RegexOptions.IgnoreCase),
            RegexHoy = new Regex(@"\btoday\b", RegexOptions.IgnoreCase),
            RegexDiaSemana = new Regex(
                @"\b(?:on\s+)?(?<dia>monday|tuesday|wednesday|thursday|friday|saturday|sunday)\b",
                RegexOptions.IgnoreCase),
            RegexMesSuelto = new Regex($@"\b({patronMesSuelto})\b", RegexOptions.IgnoreCase),
            RegexSeparadorClausulas = new Regex(@"(,|;|\band\b|\.)", RegexOptions.IgnoreCase),
            RegexMananaEsMomentoDelDia = null, // en inglés "tomorrow" y "morning" son palabras distintas: no hace falta.
            EventoSinTitulo = "(Untitled event)",
            MotivoFechaHeredada = "No date was given: the previous event's date was used.",
            MotivoSinFechaExacta = "No exact date was given.",
            MotivoRevisaDia = "No exact date was given: check the day.",
            MotivoNumeroSueltoSinRespaldo = "A standalone number was read as a day of the month, but nothing confirms it (was it actually meant as a time?). Check the date.",
            MotivoHoraAsumidaTarde = "You didn't say am or pm: {0} was assumed. Check the time.",
        };
    }
}
