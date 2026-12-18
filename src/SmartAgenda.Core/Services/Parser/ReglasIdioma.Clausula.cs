using System.Globalization;
using System.Text.RegularExpressions;
using SmartAgenda.Models;

namespace SmartAgenda.Services.Parser;

internal sealed partial class ReglasIdioma
{
    public EventoPropuesto? ParsearClausula(string clausula, DateOnly fechaHoy, ContextoEntrada contexto)
    {
        var texto = clausula.Trim();
        if (texto.Length == 0) return null;

        (var duracion, texto) = ExtraerDuracion(texto);
        (var hora, var horaAsumidaTarde, texto) = ExtraerHora(texto);
        var fecha = ResolverFecha(texto, fechaHoy, contexto);

        string? motivo = null;
        var fechaFinal = fecha.Fecha;
        var bajaConfianza = fecha.BajaConfianza;
        if (fechaFinal is null)
        {
            // Sin fecha propia se hereda la del evento anterior de la misma entrada, o se asume hoy.
            fechaFinal = contexto.Fecha ?? fechaHoy;
            bajaConfianza = true;
            motivo = contexto.Fecha.HasValue ? MotivoFechaHeredada : MotivoSinFechaExacta;
        }
        else if (bajaConfianza)
        {
            motivo = fecha.PermiteSupresionSiUnico ? MotivoRevisaDia : MotivoNumeroSueltoSinRespaldo;
        }

        var titulo = LimpiarTexto(fecha.Resto);

        return new EventoPropuesto
        {
            Texto = titulo.Length == 0 ? EventoSinTitulo : titulo,
            Fecha = fechaFinal.Value,
            Hora = hora,
            Duracion = duracion,
            PermiteSupresionSiUnico = fecha.PermiteSupresionSiUnico,
            EsAmbiguo = bajaConfianza,
            MotivoAmbiguedad = motivo,
            AvisoHora = horaAsumidaTarde && hora is { } h
                ? string.Format(CultureInfo.InvariantCulture, MotivoHoraAsumidaTarde, h.ToString("HH:mm", CultureInfo.InvariantCulture))
                : null,
        };
    }

    /// <summary>"durante 1 hora", "for 30 minutes".</summary>
    private (TimeSpan? Duracion, string Resto) ExtraerDuracion(string texto)
    {
        var match = RegexDuracion.Match(texto);
        if (!match.Success) return (null, texto);

        var cantidad = int.Parse(match.Groups["cantidad"].Value, CultureInfo.InvariantCulture);
        var esMinutos = match.Groups["unidad"].Value.StartsWith("min", StringComparison.OrdinalIgnoreCase);
        var duracion = esMinutos ? TimeSpan.FromMinutes(cantidad) : TimeSpan.FromHours(cantidad);
        return (duracion, Quitar(texto, match));
    }

    /// <summary>"a las 10", "a las siete y media de la mañana", "at half past seven", "10am".</summary>
    private (TimeOnly? Hora, bool AsumidaTarde, string Resto) ExtraerHora(string texto)
    {
        var match = RegexHora.Match(texto);
        if (!match.Success || !TryParseNumero(match.Groups["h"].Value, out var h)) return (null, false, texto);
        if (!TryLeerMinutos(match, out var minutos) || h > 23 || minutos > 59) return (null, false, texto);

        var asumidaTarde = false;
        var periodo = match.Groups["periodo"];
        if (periodo.Success)
        {
            h = AplicarPeriodo(h, periodo.Value);
        }
        else if (h is >= 1 and <= 7 && !match.Groups["h"].Value.StartsWith('0'))
        {
            // Sin am/pm, "a las 7" en una agenda suele ser por la tarde; se avisa para que se revise.
            // "07:00", con cero delante, se respeta como hora de 24 h.
            h += 12;
            asumidaTarde = true;
        }

        // "las ocho menos cuarto" = 7:45: se resta después de decidir mañana o tarde sobre las ocho.
        var hora = new TimeOnly(h % 24, 0);
        hora = match.Groups["menos"].Success && minutos > 0 ? hora.AddMinutes(-minutos) : hora.AddMinutes(minutos);
        return (hora, asumidaTarde, Quitar(texto, match));
    }

    private bool TryLeerMinutos(Match hora, out int minutos)
    {
        var fraccion = hora.Groups["frac"];
        if (fraccion.Success)
        {
            minutos = fraccion.Value.ToLowerInvariant() is "media" or "half" ? 30 : 15;
            return true;
        }

        minutos = 0;
        var grupo = hora.Groups["m"];
        return !grupo.Success || TryParseNumero(grupo.Value, out minutos);
    }

    /// <summary>Pasa la hora a 24 h según "pm", "p. m.", "de la tarde", "in the morning"...</summary>
    private static int AplicarPeriodo(int hora, string periodo)
    {
        var limpio = Regex.Replace(periodo.ToLowerInvariant(), @"[.\s]", "");
        var esPm = limpio.StartsWith('p') || ContieneAlguna(limpio, "tarde", "noche", "afternoon", "evening", "night");
        var esAm = limpio.StartsWith('a') || ContieneAlguna(limpio, "mañana", "manana", "morning");
        if (esPm && hora < 12) return hora + 12;
        if (esAm && hora == 12) return 0;
        return hora;
    }

    private static bool ContieneAlguna(string texto, params string[] palabras) =>
        palabras.Any(p => texto.Contains(p, StringComparison.Ordinal));

    private FechaResuelta ResolverFecha(string texto, DateOnly fechaHoy, ContextoEntrada contexto)
    {
        if (FechaRelativa(texto, fechaHoy) is var (fecha, match))
        {
            return new FechaResuelta(fecha, Quitar(texto, match), BajaConfianza: false, PermiteSupresionSiUnico: true);
        }

        return ResolverFechaExplicitaODiaSemana(texto, fechaHoy, contexto);
    }

    /// <summary>"pasado mañana", "dentro de 3 días", "el próximo lunes", "este viernes", "mañana", "hoy".</summary>
    private (DateOnly Fecha, Match Match)? FechaRelativa(string texto, DateOnly hoy)
    {
        if (RegexPasadoManana.Match(texto) is { Success: true } pasado)
        {
            return (hoy.AddDays(2), pasado);
        }

        if (RegexDentroDeDias.Match(texto) is { Success: true } dentro && TryParseNumero(dentro.Groups["n"].Value, out var dias))
        {
            return (hoy.AddDays(dias), dentro);
        }

        if (RegexProximoDia.Match(texto) is { Success: true } proximo && Dias.TryGetValue(proximo.Groups["dia"].Value, out var diaProximo))
        {
            return (hoy.AddDays(DiasHasta(hoy, diaProximo, incluyeHoy: false)), proximo);
        }

        if (RegexEsteDia.Match(texto) is { Success: true } este && Dias.TryGetValue(este.Groups["dia"].Value, out var diaEste))
        {
            return (hoy.AddDays(DiasHasta(hoy, diaEste, incluyeHoy: true)), este);
        }

        if (RegexManana.Match(texto) is { Success: true } manana && RegexMananaEsMomentoDelDia?.IsMatch(texto) != true)
        {
            return (hoy.AddDays(1), manana);
        }

        if (RegexHoy.Match(texto) is { Success: true } deHoy)
        {
            return (hoy, deHoy);
        }

        return null;
    }

    private FechaResuelta ResolverFechaExplicitaODiaSemana(string texto, DateOnly fechaHoy, ContextoEntrada contexto)
    {
        var matchDiaSemana = RegexDiaSemana.Match(texto) is { Success: true } semana ? semana : null;
        DayOfWeek? diaSemana = matchDiaSemana is not null && Dias.TryGetValue(matchDiaSemana.Groups["dia"].Value, out var valorSemana)
            ? valorSemana
            : null;

        var dia = 0;
        var matchFecha = RegexFechaExplicita.Match(texto) is { Success: true } explicita
                         && TryParseNumero(explicita.Groups["dia"].Value, out dia) && dia is >= 1 and <= 31
            ? explicita
            : null;

        texto = QuitarTramos(texto, matchFecha, matchDiaSemana);

        if (matchFecha is not null)
        {
            return ResolverDiaDelMes(texto, dia, matchFecha, diaSemana, fechaHoy, contexto);
        }

        if (diaSemana is { } soloDiaSemana)
        {
            return new FechaResuelta(fechaHoy.AddDays(DiasHasta(fechaHoy, soloDiaSemana, incluyeHoy: true)), texto, true, true);
        }

        return new FechaResuelta(null, texto, true, true);
    }

    private FechaResuelta ResolverDiaDelMes(
        string texto, int dia, Match matchFecha, DayOfWeek? diaSemana, DateOnly fechaHoy, ContextoEntrada contexto)
    {
        int? mesExplicito = matchFecha.Groups["mes"].Success && Meses.TryGetValue(matchFecha.Groups["mes"].Value, out var valorMes)
            ? valorMes
            : null;

        // El mes tiene respaldo si se dijo en esta cláusula o en una anterior de la misma entrada
        // ("...el dos de octubre... y el primero..."). Si no, el número suelto es poco fiable.
        var mesConRespaldo = mesExplicito ?? contexto.Mes;
        var (año, mes) = SiguienteFechaNoPasada(dia, mesConRespaldo ?? fechaHoy.Month, contexto.Año, mesConRespaldo is not null, fechaHoy);

        if (mes is < 1 or > 12 || dia > DateTime.DaysInMonth(año, mes))
        {
            return new FechaResuelta(null, texto, true, true);
        }

        var fecha = new DateOnly(año, mes, dia);

        // Un número sin mes que no cuadra con el día de la semana dicho ("domingo las 6")
        // probablemente no era una fecha: manda el día de la semana.
        if (mesConRespaldo is null && diaSemana is { } semana && fecha.DayOfWeek != semana)
        {
            return new FechaResuelta(fechaHoy.AddDays(DiasHasta(fechaHoy, semana, incluyeHoy: true)), texto, false, true);
        }

        // Sin mes ni día de la semana, un número suelto nunca se da por bueno sin confirmar.
        if (mesConRespaldo is null && diaSemana is null)
        {
            return new FechaResuelta(fecha, texto, true, false);
        }

        if (mesExplicito.HasValue) contexto.Mes = mesExplicito.Value;
        return new FechaResuelta(fecha, texto, false, true);
    }

    /// <summary>
    /// Nadie apunta algo que ya pasó: "el 5 de enero" dicho en diciembre es el del año que viene,
    /// y "el 3" dicho el día 28 es el del mes que viene.
    /// </summary>
    private static (int Año, int Mes) SiguienteFechaNoPasada(int dia, int mes, int año, bool mesConRespaldo, DateOnly fechaHoy)
    {
        var esValida = mes is >= 1 and <= 12 && dia <= DateTime.DaysInMonth(año, mes);
        if (!esValida || new DateOnly(año, mes, dia) >= fechaHoy) return (año, mes);
        if (mesConRespaldo) return (año + 1, mes);

        var siguiente = new DateOnly(año, mes, 1).AddMonths(1);
        return (siguiente.Year, siguiente.Month);
    }

    private static int DiasHasta(DateOnly desde, DayOfWeek dia, bool incluyeHoy)
    {
        var diferencia = ((int)dia - (int)desde.DayOfWeek + 7) % 7;
        return diferencia == 0 && !incluyeHoy ? 7 : diferencia;
    }

    private static string Quitar(string texto, Match match) => texto.Remove(match.Index, match.Length);

    /// <summary>Quita primero el tramo que va más tarde, para no mover el índice del otro.</summary>
    private static string QuitarTramos(string texto, params Match?[] tramos)
    {
        foreach (var tramo in tramos.OfType<Match>().OrderByDescending(m => m.Index))
        {
            texto = Quitar(texto, tramo);
        }

        return texto;
    }

    private string LimpiarTexto(string texto)
    {
        var resultado = QuitarPuntuacionDeLosBordes(texto);

        bool cambiado;
        do
        {
            cambiado = false;
            foreach (var muletilla in Muletillas)
            {
                var patron = new Regex($@"^{Regex.Escape(muletilla)}\b", RegexOptions.IgnoreCase);
                var nuevo = patron.Replace(resultado, "").TrimStart();
                if (nuevo != resultado)
                {
                    resultado = nuevo;
                    cambiado = true;
                }
            }
        }
        while (cambiado);

        resultado = QuitarPuntuacionDeLosBordes(resultado);
        return resultado.Length > 0 ? char.ToUpper(resultado[0], CultureInfo.CurrentCulture) + resultado[1..] : resultado;
    }

    private static string QuitarPuntuacionDeLosBordes(string texto)
    {
        var resultado = Regex.Replace(texto, @"\s+", " ").Trim();
        resultado = Regex.Replace(resultado, @"^[,.;]\s*", "");
        return Regex.Replace(resultado, @"\s*[,.;]\s*$", "").Trim();
    }

    private sealed record FechaResuelta(DateOnly? Fecha, string Resto, bool BajaConfianza, bool PermiteSupresionSiUnico);
}
