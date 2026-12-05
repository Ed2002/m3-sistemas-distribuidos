using System.Text.Json.Nodes;

namespace FarcasterInspector.Commands;

public static class Fixtures
{
    /// <summary>Procura o arquivo como informado, ao lado do binário, e subindo diretórios (./fixtures, ../fixtures...).</summary>
    public static string? Find(string path)
    {
        if (File.Exists(path)) return Path.GetFullPath(path);
        var alt = Path.Combine(AppContext.BaseDirectory, path);
        if (File.Exists(alt)) return alt;
        foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            var dir = new DirectoryInfo(start);
            while (dir != null)
            {
                var cand = Path.Combine(dir.FullName, path);
                if (File.Exists(cand)) return cand;
                cand = Path.Combine(dir.FullName, "fixtures", path);
                if (File.Exists(cand)) return cand;
                dir = dir.Parent;
            }
        }
        return null;
    }

    public static JsonNode Load(string path)
    {
        var f = Find(path) ?? throw new FileNotFoundException($"Arquivo não encontrado: {path}");
        return JsonNode.Parse(File.ReadAllText(f), documentOptions: new System.Text.Json.JsonDocumentOptions { CommentHandling = System.Text.Json.JsonCommentHandling.Skip })!;
    }
}
