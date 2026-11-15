using System.Text.Json;
using System.Text.Json.Serialization;

namespace ClassicEvolution.Core;

public static class SettingsLoader
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false
    };

    /// <summary>Loads a strict JSON configuration and validates the project constraints.</summary>
    /// <exception cref="InvalidDataException">The file is inaccessible or its settings are invalid.</exception>
    public static ProjectSettings Load(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new InvalidDataException("A configuration file path is required.");
        }

        string json;
        try
        {
            json = File.ReadAllText(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw new InvalidDataException("The configuration file could not be read.", exception);
        }

        ProjectSettings settings;
        try
        {
            settings = JsonSerializer.Deserialize<ProjectSettings>(json, SerializerOptions)
                ?? throw new InvalidDataException("The configuration must be a JSON object.");
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("The configuration JSON is invalid or does not match the expected schema.", exception);
        }

        settings.Validate();
        return settings;
    }
}
