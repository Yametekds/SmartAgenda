using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace SmartAgenda.Acceso;

/// <summary>
/// Contraseña de acceso para otros dispositivos de la red. Desde el propio equipo (localhost) no se
/// pide, salvo con "Acceso:PermitirLocalSinContrasena": false.
///
/// La contraseña sale, por orden, de la configuración ("Acceso:Contrasena", p. ej. con la variable
/// de entorno Acceso__Contrasena) o del archivo Data/acceso.pwd. Si no hay ninguna, se genera una
/// aleatoria la primera vez, se guarda en ese archivo y se muestra en la consola al arrancar.
/// </summary>
public sealed class AccesoService
{
    // Sin caracteres que se confundan entre sí al teclearlos en el móvil (0/O, 1/l/I).
    private const string AlfabetoContrasena = "abcdefghjkmnpqrstuvwxyz23456789";

    private readonly byte[] _hashContrasena;

    public bool PermitirLocalSinContrasena { get; }

    public AccesoService(IWebHostEnvironment env, IConfiguration config, ILogger<AccesoService> logger)
    {
        PermitirLocalSinContrasena = config.GetValue("Acceso:PermitirLocalSinContrasena", true);

        var contrasena = config["Acceso:Contrasena"];
        if (string.IsNullOrWhiteSpace(contrasena))
        {
            var ruta = Path.Combine(env.ContentRootPath, "Data", "acceso.pwd");
            if (File.Exists(ruta))
            {
                contrasena = File.ReadAllText(ruta).Trim();
            }

            if (string.IsNullOrWhiteSpace(contrasena))
            {
                contrasena = GenerarContrasena();
                Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);
                File.WriteAllText(ruta, contrasena);
                logger.LogWarning(
                    "Se ha creado la contraseña de acceso para otros dispositivos: {Contrasena} (guardada en {Ruta}; cámbiala editando ese archivo).",
                    contrasena, ruta);
            }
        }

        _hashContrasena = SHA256.HashData(Encoding.UTF8.GetBytes(contrasena));
    }

    public bool EsCorrecta(string? intento) =>
        intento is not null &&
        CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(intento.Trim())), _hashContrasena);

    /// <summary>La petición viene del propio equipo donde corre la app.</summary>
    public static bool EsLocal(HttpContext ctx) =>
        ctx.Connection.RemoteIpAddress is { } ip && IPAddress.IsLoopback(ip);

    /// <summary>Solo rutas de esta misma app, para que "volver" no sirva para redirigir a otra web.</summary>
    public static string RutaDeVueltaSegura(string? volver) =>
        !string.IsNullOrEmpty(volver) && volver.StartsWith('/') && !volver.StartsWith("//", StringComparison.Ordinal) && !volver.StartsWith("/\\", StringComparison.Ordinal)
            ? volver
            : "/";

    private static string GenerarContrasena()
    {
        var caracteres = new char[12];
        for (var i = 0; i < caracteres.Length; i++)
        {
            caracteres[i] = AlfabetoContrasena[RandomNumberGenerator.GetInt32(AlfabetoContrasena.Length)];
        }
        // En grupos de 4 ("abcd-efgh-jkmn"), más fácil de copiar a mano.
        return $"{new string(caracteres, 0, 4)}-{new string(caracteres, 4, 4)}-{new string(caracteres, 8, 4)}";
    }
}
