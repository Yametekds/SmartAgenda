using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http.HttpResults;

namespace SmartAgenda.Acceso;

/// <summary>Página de contraseña y la regla que obliga a pasar por ella desde otros dispositivos.</summary>
internal static class AccesoEndpoints
{
    public const string Ruta = "/acceso";

    private const string PoliticaIntentos = "acceso";
    private static readonly TimeSpan EsperaTrasFallo = TimeSpan.FromSeconds(1);

    public static IServiceCollection AddAcceso(this IServiceCollection services)
    {
        services.AddSingleton<AccesoService>();

        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(opciones =>
            {
                opciones.Cookie.Name = "smartagenda_acceso";
                opciones.Cookie.HttpOnly = true;
                opciones.Cookie.SameSite = SameSiteMode.Lax;
                opciones.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                opciones.ExpireTimeSpan = TimeSpan.FromDays(180);
                opciones.SlidingExpiration = true;
                opciones.LoginPath = Ruta;
            });

        // Contra quien intente adivinar la contraseña: 5 intentos por minuto y por IP.
        services.AddRateLimiter(opciones =>
        {
            opciones.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            opciones.AddPolicy(PoliticaIntentos, ctx => RateLimitPartition.GetFixedWindowLimiter(
                ctx.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1) }));
        });

        return services;
    }

    /// <summary>
    /// Todo (páginas, la conexión de Blazor y la API) exige haber entrado con la contraseña, salvo
    /// la propia página de acceso y, si así está configurado, las peticiones desde el mismo equipo.
    /// </summary>
    public static IApplicationBuilder UseAccesoObligatorio(this IApplicationBuilder app)
    {
        var acceso = app.ApplicationServices.GetRequiredService<AccesoService>();

        return app.Use(async (ctx, next) =>
        {
            var permitido = ctx.User.Identity?.IsAuthenticated == true
                || (acceso.PermitirLocalSinContrasena && AccesoService.EsLocal(ctx))
                || ctx.Request.Path.StartsWithSegments(Ruta);
            if (permitido)
            {
                await next();
                return;
            }

            if (ctx.Request.Path.StartsWithSegments("/api"))
            {
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }

            var volver = ctx.Request.Path + ctx.Request.QueryString;
            ctx.Response.Redirect($"{Ruta}?volver={Uri.EscapeDataString(volver)}");
        });
    }

    public static IEndpointRouteBuilder MapAcceso(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(Ruta, (HttpContext ctx, string? volver) =>
            Pagina(ctx.Request, AccesoService.RutaDeVueltaSegura(volver), error: false));

        endpoints.MapPost(Ruta, EntrarAsync).DisableAntiforgery().RequireRateLimiting(PoliticaIntentos);

        return endpoints;
    }

    private static async Task<IResult> EntrarAsync(HttpContext ctx, AccesoService acceso)
    {
        var formulario = await ctx.Request.ReadFormAsync();
        var volver = AccesoService.RutaDeVueltaSegura(formulario["volver"]);

        if (!acceso.EsCorrecta(formulario["contrasena"]))
        {
            await Task.Delay(EsperaTrasFallo, ctx.RequestAborted);
            return Pagina(ctx.Request, volver, error: true);
        }

        var identidad = new ClaimsIdentity([new Claim(ClaimTypes.Name, "propietario")], CookieAuthenticationDefaults.AuthenticationScheme);
        await ctx.SignInAsync(new ClaimsPrincipal(identidad), new AuthenticationProperties { IsPersistent = true });
        return Results.Redirect(volver);
    }

    private static RazorComponentResult<PaginaAcceso> Pagina(HttpRequest request, string volver, bool error) =>
        new(new { Ingles = PrefiereIngles(request), Volver = volver, Error = error })
        {
            StatusCode = error ? StatusCodes.Status401Unauthorized : StatusCodes.Status200OK,
        };

    private static bool PrefiereIngles(HttpRequest request) =>
        !request.Headers.AcceptLanguage.ToString().TrimStart().StartsWith("es", StringComparison.OrdinalIgnoreCase);
}
