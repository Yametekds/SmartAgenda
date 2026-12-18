using SmartAgenda.Services;
using SmartAgenda.Services.Sincronizacion;

namespace SmartAgenda.Hosting;

/// <summary>
/// Al arrancar, inicia la sincronización periódica con Google Calendar y prepara el modelo de voz
/// en segundo plano, sin retrasar el inicio.
/// </summary>
internal sealed class TareasDeArranque(
    SincronizacionService sincronizacion,
    TranscripcionAudioService transcripcion,
    ILogger<TareasDeArranque> logger) : BackgroundService
{
    private static readonly TimeSpan IntervaloSincronizacion = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        sincronizacion.IniciarPeriodica(IntervaloSincronizacion);

        try
        {
            await transcripcion.PrepararAsync();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "No se pudo preparar el modelo de voz al arrancar; se reintentará en el primer dictado.");
        }
    }
}
