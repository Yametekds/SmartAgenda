using System.Security.Cryptography.X509Certificates;

namespace SmartAgenda.Hosting;

/// <summary>
/// HTTPS para usar la app desde el móvil. Se usa, por orden, el certificado de Tailscale
/// (Data/tailscale-cert.*), que el móvil ya reconoce, o uno autofirmado para la red local
/// (Data/dev-cert.pfx), que hay que instalar en el móvil. Ninguno se sube al repositorio.
/// </summary>
internal static class CertificadoHttps
{
    private const int PuertoHttp = 5203;
    private const int PuertoHttps = 7094;

    public static WebApplicationBuilder UsarCertificadoLocalSiExiste(this WebApplicationBuilder builder, string carpetaDatos)
    {
        var certificado = Cargar(carpetaDatos);
        if (certificado is not null)
        {
            builder.WebHost.ConfigureKestrel(opciones =>
            {
                opciones.ListenAnyIP(PuertoHttp);
                opciones.ListenAnyIP(PuertoHttps, escucha => escucha.UseHttps(certificado));
            });
        }

        return builder;
    }

    private static X509Certificate2? Cargar(string carpetaDatos)
    {
        var tailscaleCrt = Path.Combine(carpetaDatos, "tailscale-cert.crt");
        var tailscaleKey = Path.Combine(carpetaDatos, "tailscale-cert.key");
        if (File.Exists(tailscaleCrt) && File.Exists(tailscaleKey))
        {
            // En Windows, un certificado PEM se reexporta a PFX para que Kestrel pueda usar la clave privada.
            using var pem = X509Certificate2.CreateFromPemFile(tailscaleCrt, tailscaleKey);
            return X509CertificateLoader.LoadPkcs12(pem.Export(X509ContentType.Pfx), password: null);
        }

        var lanPfx = Path.Combine(carpetaDatos, "dev-cert.pfx");
        var lanPwd = Path.Combine(carpetaDatos, "dev-cert.pwd");
        if (File.Exists(lanPfx) && File.Exists(lanPwd))
        {
            return X509CertificateLoader.LoadPkcs12FromFile(lanPfx, File.ReadAllText(lanPwd).Trim());
        }

        return null;
    }
}
