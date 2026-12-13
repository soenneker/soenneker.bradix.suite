using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Soenneker.Bradix.Suite.Demo;

// Read the same Razor files used to render previews so examples cannot drift from their source.
public sealed class DemoSourceService(HttpClient http)
{
    private readonly Dictionary<string, Task<string[]>> _sources = new(StringComparer.Ordinal);

    public async Task<string> GetExample(string file, int index)
    {
        if (!_sources.TryGetValue(file, out var load))
            _sources[file] = load = LoadExamples(file);

        string[] examples;
        try { examples = await load; }
        catch
        {
            if (_sources.TryGetValue(file, out var current) && ReferenceEquals(load, current))
                _sources.Remove(file);
            throw;
        }

        if ((uint)index >= (uint)examples.Length)
            throw new InvalidOperationException($"Example {index} is missing from {file}.");
        return examples[index];
    }

    private async Task<string[]> LoadExamples(string file)
    {
        string source = (await http.GetStringAsync($"_sources/{file}.txt")).Replace("\r\n", "\n", StringComparison.Ordinal);
        MatchCollection examples = Regex.Matches(source, @"<DemoExample\b[^>]*>(.*?)</DemoExample>", RegexOptions.Singleline);
        string imports = string.Join('\n', source.Split('\n').Where(line => line.StartsWith("@using ", StringComparison.Ordinal)));
        int codeStart = source.IndexOf("\n@code", StringComparison.Ordinal);
        string code = codeStart >= 0 ? source[codeStart..].TrimEnd() : "";
        var results = new string[examples.Count];
        for (int i = 0; i < results.Length; i++)
        {
            string[] lines = examples[i].Groups[1].Value.Trim('\n', '\r').Split('\n');
            int indent = lines.Where(line => !string.IsNullOrWhiteSpace(line)).Min(line => line.Length - line.TrimStart().Length);
            string markup = string.Join('\n', lines.Select(line => line.Length >= indent ? line[indent..] : line)).Trim();
            results[i] = $"@using Soenneker.Bradix\n{imports}\n{markup}\n{code}".Trim();
        }
        return results;
    }
}
