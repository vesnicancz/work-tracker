using System.Text.Json;
using System.Text.Json.Nodes;

namespace WorkTracker.Plugin.Mcp;

/// <summary>
/// Checks the arguments of a tool call against the tool's input schema before the SDK binds them. The
/// SDK would ignore an unknown argument and answer anything else only with "An error occurred", so
/// the model couldn't tell what to correct.
/// </summary>
internal static class ArgumentCheck
{
	/// <returns>What is wrong with the arguments, or <c>null</c> when nothing is.</returns>
	public static string? FindProblem(JsonElement schema, IDictionary<string, JsonElement>? arguments)
	{
		arguments ??= new Dictionary<string, JsonElement>();
		var properties = schema.TryGetProperty("properties", out var found) ? found : default;
		var names = properties.ValueKind == JsonValueKind.Object
			? properties.EnumerateObject().Select(p => p.Name).ToList()
			: [];

		if (arguments.Keys.FirstOrDefault(key => !names.Contains(key)) is { } unknown)
		{
			return names.Count == 0
				? $"Unknown argument '{unknown}'. This tool takes no arguments."
				: $"Unknown argument '{unknown}'. This tool takes {string.Join(", ", names)}.";
		}

		if (schema.TryGetProperty("required", out var required))
		{
			foreach (var name in required.EnumerateArray().Select(r => r.GetString()!))
			{
				if (!arguments.TryGetValue(name, out var value) || value.ValueKind == JsonValueKind.Null)
				{
					return $"Missing argument '{name}'.";
				}
			}
		}

		foreach (var (name, value) in arguments)
		{
			if (FindValueProblem(name, properties.GetProperty(name), value) is { } problem)
			{
				return problem;
			}
		}

		return null;
	}

	/// <summary>
	/// Tells the client up front that arguments the schema doesn't list are refused.
	/// </summary>
	public static JsonElement RefuseOtherProperties(JsonElement schema)
	{
		var node = JsonNode.Parse(schema.GetRawText())!.AsObject();
		node["additionalProperties"] = false;
		return JsonSerializer.SerializeToElement(node);
	}

	private static string? FindValueProblem(string name, JsonElement property, JsonElement value)
	{
		var types = property.TryGetProperty("type", out var type)
			? type.ValueKind == JsonValueKind.Array ? type.EnumerateArray().Select(t => t.GetString()).ToList() : [type.GetString()]
			: [];

		if (value.ValueKind == JsonValueKind.Null)
		{
			return types.Contains("null") ? null : $"'{name}' can't be null.";
		}

		if (types.Contains("integer"))
		{
			return value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out _) ? null : $"'{name}' must be a whole number.";
		}

		if (types.Contains("boolean"))
		{
			return value.ValueKind is JsonValueKind.True or JsonValueKind.False ? null : $"'{name}' must be true or false.";
		}

		if (property.TryGetProperty("enum", out var allowed))
		{
			var values = allowed.EnumerateArray().Select(a => a.GetString()!).ToList();
			return value.ValueKind == JsonValueKind.String && values.Contains(value.GetString()!, StringComparer.OrdinalIgnoreCase)
				? null
				: $"'{name}' must be one of {string.Join(", ", values)}.";
		}

		if (types.Contains("string") && value.ValueKind != JsonValueKind.String)
		{
			return $"'{name}' must be a string.";
		}

		return property.TryGetProperty("format", out var format) ? FindFormatProblem(name, format.GetString(), value) : null;
	}

	/// <summary>
	/// Reads the value the way binding will, so that what passes here also binds.
	/// </summary>
	private static string? FindFormatProblem(string name, string? format, JsonElement value)
	{
		try
		{
			switch (format)
			{
				case "date":
					value.Deserialize<DateOnly>();
					return null;
				case "date-time":
					value.Deserialize<DateTimeOffset>();

					// Binding would take a date alone as its midnight
					return value.GetString()!.Contains('T') ? null : $"'{name}' must be a date and time, not only a date.";
				case "uuid":
					value.Deserialize<Guid>();
					return null;
				default:
					return null;
			}
		}
		catch (JsonException)
		{
			return format switch
			{
				"date" => $"'{name}' must be a date, yyyy-MM-dd.",
				"uuid" => $"'{name}' must be an id as the tools return it, such as 3f2504e0-4f89-41d3-9a0c-0305e82c3301.",
				_ => $"'{name}' must be a date and time, ISO 8601 with an offset."
			};
		}
	}
}
