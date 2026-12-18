using System.Security.Cryptography;
using SmartAgenda.Services;

namespace SmartAgenda.InicioGoogle;

/// <summary>
/// Inicio de sesión con Google en el navegador del usuario, igual desde el móvil que desde el PC.
/// La dirección de vuelta usa la misma dirección por la que se abre la app y tiene que estar dada
/// de alta en las credenciales de Google Cloud (ver README).
/// </summary>
internal static class GoogleEndpoints
{
    private const string CookieEstado = "smartagenda_google_estado";

    public static IEndpointRouteBuilder MapGoogle(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(GoogleCalendarService.RutaConectar, Conectar);
        endpoints.MapGet(GoogleCalendarService.RutaCallback, VolverDeGoogleAsync);
        return endpoints;
    }

    private static IResult Conectar(HttpContext ctx, GoogleCalendarService google)
    {
        if (!google.EstaConfigurado) return Results.Redirect("/?google=error");

        // Google devuelve el "state" tal cual: así se comprueba que la vuelta viene de un inicio
        // de sesión que empezó aquí y no de un enlace preparado por otro.
        var estado = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        ctx.Response.Cookies.Append(CookieEstado, estado, new CookieOptions
        {
            HttpOnly = true,
            Secure = ctx.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            MaxAge = TimeSpan.FromMinutes(10),
        });
        return Results.Redirect(google.CrearUrlAutorizacion(RedirectUri(ctx.Request), estado));
    }

    private static async Task<IResult> VolverDeGoogleAsync(
        HttpContext ctx, GoogleCalendarService google, ILogger<GoogleCalendarService> logger, string? code, string? state, string? error)
    {
        var estadoEsperado = ctx.Request.Cookies[CookieEstado];
        ctx.Response.Cookies.Delete(CookieEstado);

        if (error is not null || string.IsNullOrEmpty(code) || string.IsNullOrEmpty(estadoEsperado) || state != estadoEsperado)
        {
            logger.LogWarning("Vuelta de Google rechazada (error: {Error}, state válido: {StateOk}).", error, state == estadoEsperado);
            return Results.Redirect("/?google=error");
        }

        try
        {
            await google.CompletarAutorizacionAsync(code, RedirectUri(ctx.Request), ctx.RequestAborted);
            return Results.Redirect("/?google=ok");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "No se pudo canjear el código de Google por un token.");
            return Results.Redirect("/?google=error");
        }
    }

    private static string RedirectUri(HttpRequest request) => $"{request.Scheme}://{request.Host}{GoogleCalendarService.RutaCallback}";
}
