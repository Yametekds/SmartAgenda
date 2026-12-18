using Microsoft.Extensions.Logging;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace SmartAgenda.Services;

/// <summary>
/// Detecta si un audio contiene voz con Silero VAD (https://github.com/snakers4/silero-vad),
/// ejecutado en local con ONNX Runtime. Filtra el audio antes de Whisper para que no invente
/// texto a partir de música, ruido o silencio.
/// </summary>
public sealed class DeteccionVozService : IDisposable
{
    private const int SampleRate = 16000;

    // Tamaño de ventana con el que se entrenó Silero VAD a 16 kHz.
    private const int TamanoVentana = 512;

    // El umbral recomendado es 0.5, pero con el micrófono del móvil la voz real no pasaba de 0.24.
    private const float UmbralVoz = 0.2f;

    private const string UrlModelo = "https://raw.githubusercontent.com/snakers4/silero-vad/v6.3/src/silero_vad/data/silero_vad.onnx";
    private const string Sha256Modelo = "f6f4407b41e05e277e7f5cfd9b9ae957b1dfe763c6076a934734c0b448e09b31";

    private readonly string _modeloPath;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly ILogger<DeteccionVozService> _logger;
    private InferenceSession? _sesion;

    public DeteccionVozService(IRutasApp rutas, ILogger<DeteccionVozService> logger)
    {
        var dir = Path.Combine(rutas.CarpetaDatos, "modelo-voz");
        Directory.CreateDirectory(dir);
        _modeloPath = Path.Combine(dir, "silero-vad-v6.3.onnx");
        _logger = logger;
    }

    /// <summary>
    /// Verdadero si en algún tramo de las muestras (PCM float, 16kHz, mono) se detecta voz por
    /// encima del umbral. Si el audio es demasiado corto para analizar, asume que sí hay voz
    /// (que lo decida Whisper) en vez de descartarlo a ciegas.
    /// </summary>
    public async Task<bool> TieneVozAsync(float[] muestras)
    {
        _logger.LogInformation("VAD: recibidas {N} muestras ({Seg:F1}s)", muestras.Length, muestras.Length / (double)SampleRate);

        if (muestras.Length < TamanoVentana)
        {
            _logger.LogInformation("VAD: audio demasiado corto para analizar, se asume que hay voz.");
            return true;
        }

        await _lock.WaitAsync();
        try
        {
            await AsegurarModeloAsync();
            _sesion ??= new InferenceSession(_modeloPath);

            var estado = new DenseTensor<float>(new[] { 2, 1, 128 });
            var srTensor = new DenseTensor<long>(new long[] { SampleRate }, Array.Empty<int>());
            var probabilidadMaxima = 0f;

            for (var i = 0; i + TamanoVentana <= muestras.Length; i += TamanoVentana)
            {
                var ventana = new DenseTensor<float>(new[] { 1, TamanoVentana });
                for (var j = 0; j < TamanoVentana; j++) ventana[0, j] = muestras[i + j];

                var entradas = new List<NamedOnnxValue>
                {
                    NamedOnnxValue.CreateFromTensor("input", ventana),
                    NamedOnnxValue.CreateFromTensor("state", estado),
                    NamedOnnxValue.CreateFromTensor("sr", srTensor)
                };

                using var resultados = _sesion.Run(entradas);
                var probabilidad = resultados.First(r => r.Name == "output").AsEnumerable<float>().First();
                estado = resultados.First(r => r.Name == "stateN").AsTensor<float>().ToDenseTensor();

                if (probabilidad > probabilidadMaxima) probabilidadMaxima = probabilidad;

                if (probabilidad >= UmbralVoz)
                {
                    _logger.LogInformation("VAD: voz detectada (probabilidad {P:F3} en ventana @ {Ms}ms).", probabilidad, i * 1000 / SampleRate);
                    return true;
                }
            }

            _logger.LogInformation("VAD: no se superó el umbral ({Umbral}). Probabilidad máxima observada: {Max:F3}.", UmbralVoz, probabilidadMaxima);
            return false;
        }
        finally
        {
            _lock.Release();
        }
    }

    public void Dispose()
    {
        _sesion?.Dispose();
        _lock.Dispose();
    }

    private async Task AsegurarModeloAsync()
    {
        if (File.Exists(_modeloPath)) return;

        using var httpClient = new HttpClient();
        await using var descarga = await httpClient.GetStreamAsync(new Uri(UrlModelo));
        var temporal = _modeloPath + ".tmp";
        try
        {
            await using (var archivo = File.Create(temporal))
            {
                await ModeloVoz.CopiarVerificandoAsync(descarga, archivo, Sha256Modelo);
            }

            File.Move(temporal, _modeloPath, overwrite: true);
        }
        catch
        {
            File.Delete(temporal);
            throw;
        }
    }
}
