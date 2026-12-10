using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Homeform;

internal readonly record struct AiGenerationResult(int ExitCode, string Output, string Error);

internal static class LocalAiGenerator
{
    public static async Task<AiGenerationResult> GenerateAsync(string cliPath, string imagePath, string outputPath, CancellationToken cancellation)
    {
        if (!File.Exists(cliPath)) throw new FileNotFoundException("The selected Modelado CLI was not found.", cliPath);
        if (!File.Exists(imagePath)) throw new FileNotFoundException("The source photo was not found.", imagePath);
        var isDll = Path.GetExtension(cliPath).Equals(".dll", StringComparison.OrdinalIgnoreCase);
        var start = new ProcessStartInfo(isDll ? "dotnet" : cliPath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        if (isDll) start.ArgumentList.Add(cliPath);
        foreach (var argument in new[] { "object", imagePath, "-o", outputPath, "--provider", "auto" })
            start.ArgumentList.Add(argument);
        using var process = new Process { StartInfo = start };
        if (!process.Start()) throw new IOException("The local AI generator could not start.");
        var output = process.StandardOutput.ReadToEndAsync(cancellation);
        var error = process.StandardError.ReadToEndAsync(cancellation);
        try { await process.WaitForExitAsync(cancellation).ConfigureAwait(false); }
        catch (OperationCanceledException)
        {
            if (!process.HasExited) process.Kill(true);
            throw;
        }
        return new AiGenerationResult(process.ExitCode, await output.ConfigureAwait(false), await error.ConfigureAwait(false));
    }
}
