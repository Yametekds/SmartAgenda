using Microsoft.Extensions.DependencyInjection;
using SmartAgenda.Services;
using SmartAgenda.Services.Sincronizacion;

namespace SmartAgenda;

public static class ServiceCollectionExtensions
{
    /// <summary>Servicios comunes a la web y a la app Android. Cada app registra aparte sus rutas y su conexión con Google.</summary>
    public static IServiceCollection AddSmartAgendaCore(this IServiceCollection services)
    {
        services.AddSingleton<TareaStorageService>();
        services.AddSingleton<ParserLenguajeNaturalService>();
        services.AddSingleton<GoogleCalendarService>();
        services.AddSingleton<ICalendarioRemoto>(sp => sp.GetRequiredService<GoogleCalendarService>());
        services.AddSingleton<SincronizacionService>();
        services.AddSingleton<DeteccionVozService>();
        services.AddSingleton<TranscripcionAudioService>();
        services.AddScoped<LocalizationService>();
        return services;
    }
}
