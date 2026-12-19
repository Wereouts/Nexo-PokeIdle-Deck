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
        var file=Path.Combine(folder,"manifest.json");
        if(!File.Exists(file) || new FileInfo(file).Length>256*1024) throw new InvalidDataException("Manifesto ausente ou muito grande.");
        using var doc=JsonDocument.Parse(File.ReadAllText(file)); var r=doc.RootElement;
        if(r.GetProperty("manifest_version").GetInt32()!=3) throw new InvalidDataException("Somente Manifest V3 nesta versão.");
        foreach(var key in new[]{"permissions","optional_permissions","host_permissions","optional_host_permissions","background","action","browser_action","devtools_page","externally_connectable"})
            if(r.TryGetProperty(key,out _)) throw new InvalidDataException("API/permissão requer revisão de compatibilidade: "+key);
        if(!r.TryGetProperty("content_scripts",out var scripts) || scripts.GetArrayLength()==0) throw new InvalidDataException("Extensão deve conter content scripts.");
        foreach(var script in scripts.EnumerateArray())
        {
            if(script.GetProperty("matches").GetArrayLength()==0 ||
               !new[]{"js","css"}.Any(k=>script.TryGetProperty(k,out var list) && list.GetArrayLength()>0))
                throw new InvalidDataException("Cada script precisa de endereço e arquivo JS ou CSS.");
            foreach(var match in script.GetProperty("matches").EnumerateArray()) if(match.GetString()!="https://pokeidle.io/*") throw new InvalidDataException("Permitidos apenas scripts para https://pokeidle.io/*.");
            foreach(var type in new[]{"js","css"}) if(script.TryGetProperty(type,out var files)) foreach(var f in files.EnumerateArray())
            {
                var root=Path.GetFullPath(folder)+Path.DirectorySeparatorChar; var path=Path.GetFullPath(Path.Combine(folder,f.GetString()!));
                if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase) || !File.Exists(path)) throw new InvalidDataException("Arquivo de extensão inválido.");
            }
        }
        return $"{r.GetProperty("name").GetString()} · {r.GetProperty("version").GetString()} — manifesto aceito; teste no jogo necessário";
    }
}
