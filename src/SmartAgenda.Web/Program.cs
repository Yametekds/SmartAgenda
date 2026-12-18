using Microsoft.AspNetCore.DataProtection;
using SmartAgenda;
using SmartAgenda.Acceso;
using SmartAgenda.Components;
using SmartAgenda.Hosting;
using SmartAgenda.InicioGoogle;
using SmartAgenda.Services;

var builder = WebApplication.CreateBuilder(args);
var carpetaDatos = Path.Combine(builder.Environment.ContentRootPath, "Data");

builder.UsarCertificadoLocalSiExiste(carpetaDatos);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddSingleton<IRutasApp, RutasWeb>();
builder.Services.AddScoped<IConexionGoogle, ConexionGoogleWeb>();
builder.Services.Configure<OpcionesVoz>(builder.Configuration.GetSection(OpcionesVoz.Seccion));
builder.Services.AddSmartAgendaCore();
builder.Services.AddHostedService<TareasDeArranque>();
builder.Services.AddAcceso();

// La cookie de acceso se firma con estas claves; guardarlas en Data/ mantiene la sesión de cada
// dispositivo entre reinicios.
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(carpetaDatos, "claves-proteccion")));

var app = builder.Build();

// Si es la primera vez, la contraseña generada sale en la consola al arrancar.
app.Services.GetRequiredService<AccesoService>();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAccesoObligatorio();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddAdditionalAssemblies(typeof(SmartAgenda.Components.Pages.Home).Assembly);
app.MapAcceso();
app.MapGoogle();

await app.RunAsync();
