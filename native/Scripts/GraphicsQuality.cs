using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Homeform;

public sealed class GraphicsState
{
    [JsonPropertyName("quality")] public string Quality { get; set; } = GraphicsQuality.Standard;
    // Set while a high-quality trial launch is waiting for the user's answer.
    [JsonPropertyName("trial")] public bool Trial { get; set; }
}

public enum GraphicsStartup { Normal, ConfirmTrial, TrialIncomplete, TrialUnsupported, HighUnavailable }

// The renderer is fixed when the engine starts. High quality is tried once through a command-line
// argument and only becomes persistent, through the project settings override file, after the user
// confirms the picture. A trial that crashes therefore falls back to the standard renderer by itself.
public static class GraphicsQuality
{
    public const string Standard = "standard", High = "high";
    public const string StandardMethod = "gl_compatibility", HighMethod = "forward_plus";
    public const string OverrideFile = "graphics_override.cfg", StateFile = "graphics.json";
    public const string TrialArgument = "--homeform-graphics-trial";

    public static GraphicsState Load(string directory)
    {
        try
        {
            var state = JsonSerializer.Deserialize<GraphicsState>(File.ReadAllText(Path.Combine(directory, StateFile)));
            if (state != null && state.Quality is Standard or High) return state;
        }
        catch (Exception error) when (error is IOException or JsonException or UnauthorizedAccessException) { }
        return new GraphicsState();
    }

    private static void Save(string directory, GraphicsState state)
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, StateFile), JsonSerializer.Serialize(state));
    }

    public static void BeginTrial(string directory)
    {
        var state = Load(directory); state.Trial = true; Save(directory, state);
    }

    public static void KeepHigh(string directory)
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, OverrideFile), $"[rendering]\n\nrenderer/rendering_method=\"{HighMethod}\"\n");
        Save(directory, new GraphicsState { Quality = High });
    }

    public static void UseStandard(string directory)
    {
        string file = Path.Combine(directory, OverrideFile);
        if (File.Exists(file)) File.Delete(file);
        Save(directory, new GraphicsState());
    }

    // Decides what to tell the user at startup and clears a trial that was never answered.
    public static GraphicsStartup Startup(string directory, string method, bool trialLaunch)
    {
        var state = Load(directory); bool high = method == HighMethod;
        // The engine repeats old arguments on later restarts, so the argument counts only while a trial is open.
        trialLaunch &= state.Trial;
        if (trialLaunch && high) return GraphicsStartup.ConfirmTrial;
        if (state.Trial)
        {
            state.Trial = false; Save(directory, state);
            return trialLaunch ? GraphicsStartup.TrialUnsupported : GraphicsStartup.TrialIncomplete;
        }
        return state.Quality == High && !high ? GraphicsStartup.HighUnavailable : GraphicsStartup.Normal;
    }

    // The engine consumes its own options, so a development run has to name the project again.
    public static string[] RestartArguments(string? editorProject, string? method, string? projectFile, bool trial)
    {
        var arguments = new List<string>();
        if (editorProject != null) { arguments.Add("--path"); arguments.Add(editorProject); }
        if (method != null) { arguments.Add("--rendering-method"); arguments.Add(method); }
        if (projectFile == null && !trial) return arguments.ToArray();
        arguments.Add("--");
        if (projectFile != null) { arguments.Add("--homeform-project"); arguments.Add(projectFile); }
        if (trial) arguments.Add(TrialArgument);
        return arguments.ToArray();
    }

    public static int ShaderFailures(string log)
        => log.Split("Couldn't create Vulkan compute pipelines").Length - 1 + log.Split("Couldn't create Vulkan graphics pipeline").Length - 1;
}
