using System.Text.Json;

namespace ClikClok;

/// <summary>
/// Text for people, or with --json one JSON object per line on stdout for programs such as ClikClok GUI.
/// JSON lines are ASCII only (everything else is escaped), so they read the same in any console code page.
/// </summary>
static class Output
{
    static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static bool Json { get; set; }

    public static void Line(string text = "")
    {
        if (!Json)
            Console.WriteLine(text);
    }

    /// <summary>Writes {"event": name, ...fields} in JSON mode; does nothing in text mode.</summary>
    public static void Event(string name, object? fields = null)
    {
        if (!Json)
            return;
        var line = new Dictionary<string, object?> { ["event"] = name };
        if (fields is not null)
            foreach (var property in JsonSerializer.SerializeToElement(fields, Options).EnumerateObject())
                line[property.Name] = property.Value;
        Console.WriteLine(JsonSerializer.Serialize(line, Options));
    }

    public static void Error(string message)
    {
        Event("error", new { message });
        Console.Error.WriteLine(message);
    }
}
