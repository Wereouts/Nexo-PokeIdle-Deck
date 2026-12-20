using System.IO;
using System.Text.Json;
namespace Deck.Desktop.Services;
public static class ExtensionPolicy
{
    public static string ValidateFolder(string folder)
    {
        try { return ReadManifest(folder); }
        catch(Exception e) when(e is JsonException or InvalidOperationException or KeyNotFoundException or FormatException or ArgumentException)
        { throw new InvalidDataException("Manifesto inválido. Confira o JSON, a versão, o nome e os scripts.",e); }
    }
    private static string ReadManifest(string folder)
    {
        if(string.IsNullOrWhiteSpace(folder)) throw new InvalidDataException("Selecione uma pasta de extensão desempacotada.");
        if(!Path.IsPathFullyQualified(folder) || new Uri(Path.GetFullPath(folder)).IsUnc)
            throw new InvalidDataException("Escolha uma pasta local.");
        var root=Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder))+Path.DirectorySeparatorChar;
        string LocalFile(string name)
        {
            if(string.IsNullOrWhiteSpace(name) || Path.IsPathRooted(name) || name.Contains(':'))
                throw new InvalidDataException("Somente arquivos locais da extensão.");
            var path=Path.GetFullPath(Path.Combine(root,name));
            if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase) || !File.Exists(path))
                throw new InvalidDataException("Arquivo da extensão ausente ou fora da pasta.");
            for(FileSystemInfo? node=new FileInfo(path);node!=null;node=node is FileInfo f?f.Directory:((DirectoryInfo)node).Parent)
                if(node.Attributes.HasFlag(FileAttributes.ReparsePoint))
                    throw new InvalidDataException("Use arquivos locais sem links ou redirecionamentos.");
            return path;
        }
        var file=LocalFile("manifest.json");
        if(!File.Exists(file) || new FileInfo(file).Length>256*1024) throw new InvalidDataException("Manifesto ausente ou muito grande.");
        using var doc=JsonDocument.Parse(File.ReadAllText(file),new JsonDocumentOptions { AllowDuplicateProperties=false }); var r=doc.RootElement;
        if(r.GetProperty("manifest_version").GetInt32()!=3) throw new InvalidDataException("Somente Manifest V3 nesta versão.");
        foreach(var key in r.EnumerateObject())
            if(key.Name is not ("manifest_version" or "name" or "description" or "version" or "version_name" or "author" or "icons" or "content_scripts" or "update_url" or "homepage_url" or "minimum_chrome_version" or "default_locale" or "short_name"))
                throw new InvalidDataException("Campo não autorizado no manifesto: "+key.Name);
        if(r.TryGetProperty("icons",out var icons))
            foreach(var icon in icons.EnumerateObject())LocalFile(icon.Value.GetString()!);
        if(!r.TryGetProperty("content_scripts",out var scripts) || scripts.GetArrayLength()==0) throw new InvalidDataException("Extensão deve conter content scripts.");
        foreach(var script in scripts.EnumerateArray())
        {
            foreach(var field in script.EnumerateObject())
                if(field.Name is not ("matches" or "js" or "css" or "run_at" or "world" or "exclude_matches" or "exclude_globs" or "include_globs") &&
                   !(field.Name=="all_frames" && field.Value.ValueKind==JsonValueKind.False))
                    throw new InvalidDataException("Campo não autorizado no script: "+field.Name);
            if(script.GetProperty("matches").GetArrayLength()==0 ||
               !new[]{"js","css"}.Any(k=>script.TryGetProperty(k,out var list) && list.GetArrayLength()>0))
                throw new InvalidDataException("Cada script precisa de endereço e arquivo JS ou CSS.");
            foreach(var match in script.GetProperty("matches").EnumerateArray()) if(match.GetString()!="https://pokeidle.io/*") throw new InvalidDataException("Permitidos apenas scripts para https://pokeidle.io/*.");
            foreach(var type in new[]{"js","css"}) if(script.TryGetProperty(type,out var files)) foreach(var f in files.EnumerateArray())
            {
                LocalFile(f.GetString()!);
            }
        }
        return $"{r.GetProperty("name").GetString()} · {r.GetProperty("version").GetString()} — manifesto aceito; teste no jogo necessário";
    }
}
