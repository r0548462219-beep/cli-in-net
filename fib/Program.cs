using System.CommandLine;
using System.IO;
using System.Linq;
using System.Collections.Generic;

// =================== הגדרות ראשוניות ===================
string[] supportedLanguages = { "cs", "c", "cpp", "js", "ts", "java", "py", "rb", "go", "php", "html", "css", "json" };
var languageExtensions = new Dictionary<string, string[]>()
{
    { "cs", new string[] { ".cs" } },
    { "c", new string[] { ".c" } },
    { "cpp", new string[] { ".cpp", ".h", ".hpp" } },
    { "js", new string[] { ".js" } },
    { "ts", new string[] { ".ts" } },
    { "java", new string[] { ".java" } },
    { "py", new string[] { ".py" } },
    { "rb", new string[] { ".rb" } },
    { "go", new string[] { ".go" } },
    { "php", new string[] { ".php" } },
    { "html", new string[] { ".html", ".htm" } },
    { "css", new string[] { ".css" } },
    { "json", new string[] { ".json" } }
};

// =================== אפשרויות bundle ===================
var bundleOption = new Option<FileInfo>(new string[] { "-o", "--output" }, "File path and name") { IsRequired = true };
var languageOption = new Option<string>(new string[] { "-l", "--language" }, "Programming language(s) to include (comma separated), or 'all' for all languages") { IsRequired = true };
var noteOption = new Option<bool>(new string[] { "-n", "--note" }, "Include source notes in bundle");
var sortOption = new Option<string>(new string[] { "-s", "--sort" }, "Sort by 'name' or 'type'");
var removeEmptyLinesOption = new Option<bool>(new string[] { "-r", "--remove-empty-lines" }, "Remove empty lines from source code");
var authorOption = new Option<string>(new string[] { "-a", "--author" }, "Specify the author of the bundle");

// =================== ולידציה לשפות ===================
languageOption.AddValidator(result =>
{
    var value = result.Tokens.Count > 0 ? result.Tokens[0].Value.ToLower() : "";
    if (value != "all")
    {
        var langs = value.Split(',', StringSplitOptions.RemoveEmptyEntries);
        foreach (var lang in langs)
        {
            if (!supportedLanguages.Contains(lang.Trim()))
            {
                result.ErrorMessage = $"Invalid language: {lang}. Supported languages: {string.Join(", ", supportedLanguages)} or 'all'";
                break;
            }
        }
    }
});

bool IsValidFile(string filePath, string[] selectedLanguages)
{
    // בדיקה אם הקובץ קיים
    if (!File.Exists(filePath))
        return false;

    // התעלמות מתיקיות לא רצויות
    string lowerPath = filePath.ToLower();
    if (lowerPath.Contains("bin") || lowerPath.Contains("obj") || lowerPath.Contains("debug"))
        return false;

    // בדיקה אם הקובץ מתאים לשפה
    return IsFileOfLanguage(filePath, selectedLanguages);
}


// =================== פונקציה לסינון קבצים ===================
bool IsFileOfLanguage(string filePath, string[] selectedLanguages)
{
    if (selectedLanguages.Contains("all")) return true;
    var ext = Path.GetExtension(filePath).ToLower();
    foreach (var lang in selectedLanguages)
        if (languageExtensions.TryGetValue(lang, out var exts))
            if (exts.Contains(ext)) return true;
    return false;
}

// =================== פקודת bundle ===================
var bundleCommand = new Command("bundle", "Bundle code files to a single file");
bundleCommand.AddOption(bundleOption);
bundleCommand.AddOption(languageOption);
bundleCommand.AddOption(noteOption);
bundleCommand.AddOption(sortOption);
bundleCommand.AddOption(removeEmptyLinesOption);
bundleCommand.AddOption(authorOption);

bundleCommand.SetHandler(
    (FileInfo output, string language, bool note, string sort, bool removeEmptyLines, string author) =>
    {
        try
        {
            string fullPath = string.IsNullOrWhiteSpace(output.DirectoryName)
                ? Path.Combine(Directory.GetCurrentDirectory(), output.Name)
                : output.FullName;

            var directory = Path.GetDirectoryName(fullPath);
            if (directory == null || !Directory.Exists(directory))
            {
                Console.WriteLine("Error: File path is invalid or directory does not exist.");
                return;
            }

            File.Create(fullPath).Close();

            if (!string.IsNullOrWhiteSpace(author))
                File.AppendAllText(fullPath, $"// Author: {author}\n\n");

            var selectedLanguages = language.ToLower().Split(',', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).ToArray();

            var files = Directory.GetFiles(Directory.GetCurrentDirectory(), "*.*", SearchOption.AllDirectories)
                     .Where(f => IsValidFile(f, selectedLanguages))
                     .ToList();


            if (string.IsNullOrWhiteSpace(sort) || sort.ToLower() == "name")
                files = files.OrderBy(f => Path.GetFileName(f)).ToList();
            else if (sort.ToLower() == "type")
                files = files.OrderBy(f => Path.GetExtension(f)).ThenBy(f => Path.GetFileName(f)).ToList();

            using (var writer = new StreamWriter(fullPath, append: true))
            {
                foreach (var file in files)
                {
                    if (note)
                    {
                        var relativePath = Path.GetRelativePath(Directory.GetCurrentDirectory(), file);
                        writer.WriteLine($"// Source: {relativePath}");
                    }

                    writer.WriteLine($"// ===== File: {Path.GetFileName(file)} =====");

                    var lines = File.ReadAllLines(file);
                    if (removeEmptyLines)
                        lines = lines.Where(l => !string.IsNullOrWhiteSpace(l)).ToArray();

                    foreach (var line in lines)
                        writer.WriteLine(line);
                }
            }

            Console.WriteLine($"Bundle completed successfully! Output: {fullPath}");
        }
        catch (UnauthorizedAccessException)
        {
            Console.WriteLine("Error: You do not have permission to write to this path.");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error: {ex.Message}");
        }
    },
    bundleOption, languageOption, noteOption, sortOption, removeEmptyLinesOption, authorOption
);

// =================== פקודת create-rsp ===================
var createRspCommand = new Command("create-rsp", "Create a response file for bundle command");
createRspCommand.AddAlias("rsp");
createRspCommand.SetHandler(() =>
{
    try
    {
        Console.WriteLine("Enter output file name (or full path):");
        string output = Console.ReadLine() ?? "";

        Console.WriteLine("Enter language(s) to include (comma separated) or 'all':");
        string language = Console.ReadLine() ?? "";

        Console.WriteLine("Include source notes? (y/n):");
        string noteInput = Console.ReadLine() ?? "n";
        string note = noteInput.Trim().ToLower() == "y" ? "-n" : "";

        Console.WriteLine("Sort by? ('name' or 'type'):");
        string sort = Console.ReadLine() ?? "name";
        string sortParam = string.IsNullOrWhiteSpace(sort) ? "" : $"-s {sort}";

        Console.WriteLine("Remove empty lines? (y/n):");
        string removeEmptyInput = Console.ReadLine() ?? "n";
        string removeEmpty = removeEmptyInput.Trim().ToLower() == "y" ? "-r" : "";

        Console.WriteLine("Author name (leave empty if none):");
        string author = Console.ReadLine() ?? "";
        string authorParam = string.IsNullOrWhiteSpace(author) ? "" : $"-a \"{author}\"";

        string fullCommand = $"-o \"{output}\" -l {language} {note} {sortParam} {removeEmpty} {authorParam}".Trim();

        Console.WriteLine("Enter response file name (example: bundle.rsp):");
        string rspFileName = Console.ReadLine() ?? "bundle.rsp";

        File.WriteAllText(rspFileName, fullCommand);
        Console.WriteLine($"Response file '{rspFileName}' created successfully!");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Error creating response file: {ex.Message}");
    }
});

// =================== RootCommand ===================
var rootCommand = new RootCommand("Root command for File Bundler CLI");
rootCommand.AddCommand(bundleCommand);
rootCommand.AddCommand(createRspCommand);

await rootCommand.InvokeAsync(args);
