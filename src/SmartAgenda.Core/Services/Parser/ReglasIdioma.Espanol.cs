using System.Text.RegularExpressions;

namespace SmartAgenda.Services.Parser;

internal sealed partial class ReglasIdioma
{
    private static ReglasIdioma CrearEspanol()
    {
        var dias = new Dictionary<string, DayOfWeek>(StringComparer.OrdinalIgnoreCase)
        {
            ["lunes"] = DayOfWeek.Monday,
            ["martes"] = DayOfWeek.Tuesday,
            ["miercoles"] = DayOfWeek.Wednesday,
            ["miércoles"] = DayOfWeek.Wednesday,
            ["jueves"] = DayOfWeek.Thursday,
            ["viernes"] = DayOfWeek.Friday,
            ["sabado"] = DayOfWeek.Saturday,
            ["sábado"] = DayOfWeek.Saturday,
            ["domingo"] = DayOfWeek.Sunday,
        };

        var meses = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["enero"] = 1, ["febrero"] = 2, ["marzo"] = 3, ["abril"] = 4, ["mayo"] = 5, ["junio"] = 6,
            ["julio"] = 7, ["agosto"] = 8, ["septiembre"] = 9, ["setiembre"] = 9, ["octubre"] = 10,
            ["noviembre"] = 11, ["diciembre"] = 12,
        };

        // "una" se excluye a propósito: es casi siempre el artículo ("una cita"), no el número 1.
        var numeros = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["cero"] = 0, ["uno"] = 1, ["primero"] = 1, ["dos"] = 2, ["tres"] = 3, ["cuatro"] = 4,
            ["cinco"] = 5, ["seis"] = 6, ["siete"] = 7, ["ocho"] = 8, ["nueve"] = 9, ["diez"] = 10,
            ["once"] = 11, ["doce"] = 12, ["trece"] = 13, ["catorce"] = 14, ["quince"] = 15,
            ["dieciseis"] = 16, ["dieciséis"] = 16, ["diecisiete"] = 17, ["dieciocho"] = 18, ["diecinueve"] = 19,
            ["veinte"] = 20, ["veintiuno"] = 21, ["veintidos"] = 22, ["veintidós"] = 22,
            ["veintitres"] = 23, ["veintitrés"] = 23, ["veinticuatro"] = 24, ["veinticinco"] = 25,
            ["veintiseis"] = 26, ["veintiséis"] = 26, ["veintisiete"] = 27, ["veintiocho"] = 28,
            ["veintinueve"] = 29, ["treinta"] = 30,
        };

        var patronNumeroPalabra = string.Join("|", numeros.Keys.OrderByDescending(k => k.Length).Select(Regex.Escape));
        var patronMes = string.Join("|", meses.Keys.Select(Regex.Escape));

        // am/pm tolerante a variaciones típicas del dictado por voz: con o sin puntos, con o sin
        // espacio entre letras ("p.m.", "p.m", "pm", "p m" son todas equivalentes).
        const string patronPeriodoDia = @"[ap]\.?\s?m\.?|de la ma[nñ]ana|de la tarde|de la noche";

        return new ReglasIdioma
        {
            Dias = dias,
            Meses = meses,
            NumerosTexto = numeros,
            Conjuncion = " y ",
            Muletillas = new[]
            {
                "tengo que", "tengo", "debo", "necesito", "quiero", "voy a", "recuerdame que",
                "recuérdame que", "recuerdame", "recuérdame", "recordar", "luego", "despues", "después",
                "entonces", "tambien", "también", "para", "del", "el", "las", "la",
                "unos", "unas", "una", "un", "a", "que"
            },
            // La hora exige "la(s)" delante, con o sin "a" (el dictado a veces la recorta), o un
            // periodo detrás, para no confundirla con un día del mes ("domingo cuatro"). No termina
            // en \b porque falla tras "p.m.". Minutos: ":30", "y media", "y veinte", "menos cuarto";
            // "y 5 de mayo" es una fecha, no minutos.
            RegexHora = new Regex(
                $@"\b(?:a\s+)?las?\s+(?<h>\d{{1,2}}|{patronNumeroPalabra})" +
                $@"(?::(?<m>\d{{2}})|\s+y\s+(?:(?<frac>media|cuarto)\b|(?<m>\d{{1,2}}|{patronNumeroPalabra})\b(?!\s+de\b))|\s+(?<menos>menos)\s+(?:(?<frac>cuarto)\b|(?<m>\d{{1,2}}|{patronNumeroPalabra})\b))?" +
                $@"(?:\s+en\s+punto)?(?:\s*(?<periodo>{patronPeriodoDia}))?" +
                $@"|\b(?<h>\d{{1,2}})(?::(?<m>\d{{2}}))?\s*(?<periodo>{patronPeriodoDia})\b",
                RegexOptions.IgnoreCase),
            // Protege la "y" de "las 7 y media" / "las siete y cuarto" / "las 7 y 20" para que no
            // se use como separador entre dos eventos distintos.
            RegexConjuncionDeHora = new Regex(
                $@"(?<=\blas?\s+(?:\d{{1,2}}|{patronNumeroPalabra}))\s+y\s+(?=(?:media|cuarto)\b|(?:\d{{1,2}}|{patronNumeroPalabra})\b(?!\s+de\b))",
                RegexOptions.IgnoreCase),
            RegexDuracion = new Regex(
                @"\b(?:durante|por|de)\s+(?<cantidad>\d+)\s*(?<unidad>horas?|h|minutos?|min)\b",
                RegexOptions.IgnoreCase),
            RegexFechaExplicita = new Regex(
                $@"\b(?:el\s+|del\s+)?(?<dia>\d{{1,2}}|{patronNumeroPalabra})\s*(?:de\s+(?<mes>{patronMes}))?\b",
                RegexOptions.IgnoreCase),
            RegexPasadoManana = new Regex(@"\bpasado\s+ma[nñ]ana\b", RegexOptions.IgnoreCase),
            RegexDentroDeDias = new Regex(
                $@"\bdentro\s+de\s+(?<n>\d+|{patronNumeroPalabra})\s+d[ií]as?\b", RegexOptions.IgnoreCase),
            RegexProximoDia = new Regex(
                @"\bel\s+pr[oó]ximo\s+(?<dia>lunes|martes|mi[eé]rcoles|jueves|viernes|s[aá]bado|domingo)\b",
                RegexOptions.IgnoreCase),
            RegexEsteDia = new Regex(
                @"\beste\s+(?<dia>lunes|martes|mi[eé]rcoles|jueves|viernes|s[aá]bado|domingo)\b",
                RegexOptions.IgnoreCase),
            RegexManana = new Regex(@"\bma[nñ]ana\b", RegexOptions.IgnoreCase),
            RegexHoy = new Regex(@"\bhoy\b", RegexOptions.IgnoreCase),
            RegexDiaSemana = new Regex(
                @"\b(el\s+|del\s+)?(?<dia>lunes|martes|mi[eé]rcoles|jueves|viernes|s[aá]bado|domingo)\b",
                RegexOptions.IgnoreCase),
            RegexMesSuelto = new Regex($@"\b({patronMes})\b", RegexOptions.IgnoreCase),
            RegexSeparadorClausulas = new Regex(@"(,|;|\by\b|\.)", RegexOptions.IgnoreCase),
            RegexMananaEsMomentoDelDia = new Regex(@"de la ma[nñ]ana", RegexOptions.IgnoreCase),
            EventoSinTitulo = "(Evento sin título)",
            MotivoFechaHeredada = "No repitió una fecha propia: se usó la del evento anterior.",
            MotivoSinFechaExacta = "No se indicó una fecha exacta.",
            MotivoRevisaDia = "No se indicó una fecha exacta: revisa el día.",
            MotivoNumeroSueltoSinRespaldo = "Se interpretó un número suelto como día del mes, pero nada lo confirma (¿era en realidad una hora?). Revisa la fecha.",
            MotivoHoraAsumidaTarde = "No dijiste si era de la mañana o de la tarde: se asumió las {0}. Revisa la hora.",
        };
    }
}
