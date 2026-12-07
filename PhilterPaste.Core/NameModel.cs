namespace PhilterPaste.Core;

/// <summary>
/// The on-device PhEye (GLiNER) model that detects person names. Names have no fixed format, so they are
/// the one kind that needs a model; everything else is pattern based. Inference runs in-process.
/// </summary>
public static class NameModel
{
    /// <summary>Folder name of the bundled model, under <c>Models\</c> in the app directory.</summary>
    public const string ModelName = "ph-eye-pii-en-xsmall";

    /// <summary>The GLiNER detection prompt: the bundled model is trained for names.</summary>
    public static readonly IReadOnlyList<string> Labels = ["name"];

    /// <summary>The model's recommended confidence threshold.</summary>
    public const double Threshold = 0.5;

    /// <summary>
    /// The bundled model directory. The <c>PHEYE_MODEL_DIR</c> environment variable, when set,
    /// overrides it (used by tests and local development).
    /// </summary>
    public static string DefaultDirectory
    {
        get
        {
            var overridden = Environment.GetEnvironmentVariable("PHEYE_MODEL_DIR");
            return !string.IsNullOrWhiteSpace(overridden)
                ? overridden
                : Path.Combine(AppContext.BaseDirectory, "Models", ModelName);
        }
    }

    /// <summary>True if <paramref name="dir"/> holds the ONNX graph, tokenizer and config GLiNER needs.</summary>
    public static bool HasModelFiles(string? dir)
    {
        if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
        {
            return false;
        }

        var hasOnnx =
            File.Exists(Path.Combine(dir, "model.onnx")) ||
            File.Exists(Path.Combine(dir, "onnx", "model.onnx")) ||
            File.Exists(Path.Combine(dir, "model_quantized.onnx")) ||
            File.Exists(Path.Combine(dir, "onnx", "model_quantized.onnx"));

        return hasOnnx
            && File.Exists(Path.Combine(dir, "spm.model"))
            && File.Exists(Path.Combine(dir, "gliner_config.json"));
    }
}
