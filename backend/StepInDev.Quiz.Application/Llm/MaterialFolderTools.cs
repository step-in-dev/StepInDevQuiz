using System.Text.Json;

namespace StepInDev.Quiz.Application.Llm;

public sealed class MaterialFolderTools : ILlmToolSession
{
    public const int MaxListedFiles = 500;
    public const int MaxGrepHits = 50;
    public const int MaxGrepSnippetChars = 300;
    public const int MaxReadBytes = 128 * 1024;
    public const int DefaultReadLineLimit = 400;
    public const int MaxInlineFiles = 100;
    public const int MaxInlineFileListChars = 4_000;
    public const int MaxAgentsFileBytes = 32 * 1024;
    public const string AgentsFileName = "AGENTS.md";

    /// <summary>File extensions accepted as text materials (also used for picker filters).</summary>
    public static IReadOnlyList<string> AllowedTextExtensions =>
        MaterialFolderFileScanner.AllowedTextExtensions;

    private static readonly LlmToolDefinition[] ToolDefinitions =
    [
        new(
            "list_files",
            "List text files in the materials folder as relative paths.",
            """
            {
              "type": "object",
              "properties": {
                "path": {
                  "type": "string",
                  "description": "Optional subdirectory relative to the materials folder."
                }
              }
            }
            """),
        new(
            "grep",
            "Search text files for a regular expression. Each hit is path:line:column:text. … means the line was shortened. Pass line to read_file as offset and column as column, or a smaller column to include text before the match.",
            """
            {
              "type": "object",
              "properties": {
                "pattern": {
                  "type": "string",
                  "description": "Regular expression to search for."
                },
                "path": {
                  "type": "string",
                  "description": "Optional relative file or directory to search."
                },
                "glob": {
                  "type": "string",
                  "description": "Optional file name glob such as *.md."
                },
                "case_insensitive": {
                  "type": "boolean",
                  "description": "If true, match without regard to case."
                }
              },
              "required": ["pattern"]
            }
            """),
        new(
            "read_file",
            "Read a text file, a range of lines (up to 400 lines per call), or part of a long line from the materials folder.",
            """
            {
              "type": "object",
              "properties": {
                "path": {
                  "type": "string",
                  "description": "Relative path of the file to read."
                },
                "offset": {
                  "type": "integer",
                  "description": "1-based file line number. Use the line number from a grep hit."
                },
                "limit": {
                  "type": "integer",
                  "description": "Maximum number of lines to return (default and max: 400). Omit or pass up to 400 to read a whole section in one call."
                },
                "column": {
                  "type": "integer",
                  "description": "1-based character index on the first line. Use the column from a grep hit, or a smaller column to include text before the match."
                }
              },
              "required": ["path"]
            }
            """)
    ];

    private readonly IMaterialFileSystem _fileSystem;

    public MaterialFolderTools(string rootPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootPath);
        if (!Directory.Exists(rootPath))
        {
            throw new DirectoryNotFoundException(rootPath);
        }

        _fileSystem = new FolderMaterialFileSystem(rootPath);
    }

    public MaterialFolderTools(IReadOnlyList<MaterialSelection> selections)
    {
        ArgumentNullException.ThrowIfNull(selections);
        var normalized = MaterialSelection.NormalizeList(selections);
        if (normalized.Count == 0)
        {
            throw new ArgumentException("At least one material selection is required.", nameof(selections));
        }

        _fileSystem = new CompositeMaterialFileSystem(normalized);
    }

    public IReadOnlyList<LlmToolDefinition> Tools => ToolDefinitions;

    public string? ReadRootAgentsFile() => _fileSystem.ReadRootAgentsFile();

    public string? TryBuildInlineFileList() =>
        _fileSystem.TryBuildInlineFileList(MaxInlineFiles, MaxInlineFileListChars);

    public Task<string> ExecuteAsync(
        string name,
        string argumentsJson,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(Execute(name, argumentsJson));
    }

    private string Execute(string name, string argumentsJson)
    {
        if (!TryParseArguments(argumentsJson, out var args, out var parseError))
        {
            return parseError;
        }

        return name switch
        {
            "list_files" => _fileSystem.ListFiles(OptionalString(args, "path")),
            "grep" => MaterialFolderFileReader.Grep(
                _fileSystem,
                OptionalString(args, "pattern"),
                OptionalString(args, "path"),
                OptionalString(args, "glob"),
                OptionalBoolean(args, "case_insensitive")),
            "read_file" => MaterialFolderFileReader.ReadFile(
                _fileSystem,
                OptionalString(args, "path"),
                OptionalInt(args, "offset"),
                OptionalInt(args, "limit"),
                OptionalInt(args, "column")),
            _ => $"Unknown tool '{name}'."
        };
    }

    private static bool TryParseArguments(string argumentsJson, out JsonElement args, out string error)
    {
        if (string.IsNullOrWhiteSpace(argumentsJson))
        {
            using var empty = JsonDocument.Parse("{}");
            args = empty.RootElement.Clone();
            error = string.Empty;
            return true;
        }

        try
        {
            using var document = JsonDocument.Parse(argumentsJson);
            args = document.RootElement.Clone();
            error = string.Empty;
            return true;
        }
        catch (JsonException)
        {
            args = default;
            error = "Invalid JSON arguments.";
            return false;
        }
    }

    private static string? OptionalString(JsonElement root, string name)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(name, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Null or JsonValueKind.Undefined => null,
            _ => value.ToString()
        };
    }

    private static bool OptionalBoolean(JsonElement root, string name)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(name, out var value))
        {
            return false;
        }

        return value.ValueKind == JsonValueKind.True
            || (value.ValueKind == JsonValueKind.String
                && bool.TryParse(value.GetString(), out var parsed)
                && parsed);
    }

    private static int? OptionalInt(JsonElement root, string name)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(name, out var value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number))
        {
            return number;
        }

        if (value.ValueKind == JsonValueKind.String && int.TryParse(value.GetString(), out var parsed))
        {
            return parsed;
        }

        return null;
    }
}
