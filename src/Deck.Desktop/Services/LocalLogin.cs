using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;

namespace Deck.Desktop.Services;

internal sealed class LocalLogin(string profile)
{
    private readonly byte[] scope=SHA256.HashData(Encoding.UTF8.GetBytes(
        Path.GetFullPath(App.DataRoot).ToUpperInvariant()+"|pokeidle.io|"+profile));
    private string FileName=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PokeIdleDeck","Access",Convert.ToHexString(scope)+".bin");
    internal bool Exists=>File.Exists(FileName);
    internal void Forget() { File.Delete(FileName); File.Delete(FileName+".tmp"); }
    internal void Save(string user,string password)
    {
        if(string.IsNullOrWhiteSpace(user)||password.Length==0) throw new InvalidDataException("Informe usuário e senha.");
        var bytes=JsonSerializer.SerializeToUtf8Bytes(new[]{user.Trim(),password});
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FileName)!);
            File.WriteAllBytes(FileName+".tmp",ProtectedData.Protect(bytes,scope,DataProtectionScope.CurrentUser));
            File.Move(FileName+".tmp",FileName,true);
        }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }

    // WebView2 also reports its built-in clipboard and PDF components in clean profiles.
    internal static bool IsRuntimeComponent(string id) =>
        id is "dgiklkfkllikcanfonkcabmbdfmgleag" or "mhjfbmdgcfjbbpaeojofohoefgiehjai";

    private static async Task<bool> HasExtension(CoreWebView2 core) =>
        (await core.Profile.GetBrowserExtensionsAsync()).Any(x=>x.IsEnabled && !IsRuntimeComponent(x.Id));

    internal async Task<string> TryOnce(CoreWebView2 core,Func<bool> current)
    {
        if(!Exists)return "Sem acesso salvo";
        const string blocked="Login automático pausado. Desative as extensões desta conta e reinicie a conta para entrar.";
        if(await HasExtension(core))return blocked;
        const string address="https://pokeidle.io/app";
        const string check="""
            if(location.origin!=='https://pokeidle.io'||location.href!=='https://pokeidle.io/app'||window!==top)return false;
            const f=document.querySelector('form#form-entrar'),u=document.querySelector('#login-id'),
                  p=document.querySelector('#login-senha'),b=document.querySelector('button#entrar');
            if(!f||!u||!p||!b||p.type!=='password'||u.form!==f||p.form!==f||b.form!==f||
               f.action!==location.href||f.target && f.target!=='_self'||b.hasAttribute('formaction')||b.hasAttribute('formtarget')||b.hasAttribute('formmethod')||!p.getClientRects().length||
               !u.getClientRects().length||u.value||p.value||f.contains(document.activeElement))return false;
            const challenge=f.querySelector('#turnstile-entrar');
            if(challenge && challenge.getClientRects().length &&
               !challenge.querySelector('[name="cf-turnstile-response"]')?.value)return false;
            if(b.disabled)return false;
            """;
        for(int i=0;i<40;i++)
        {
            await Task.Delay(1500);
            if(!current()||core.Source!=address)return "Sessão ou página alterada";
            if(await core.ExecuteScriptAsync("(()=>{"+check+"return true})()")!="true")continue;
            if(!current()||core.Source!=address||!Exists)break;
            if(await HasExtension(core))return blocked;
            if(!current()||core.Source!=address||!Exists)break;
            var clear=ProtectedData.Unprotect(File.ReadAllBytes(FileName),scope,DataProtectionScope.CurrentUser);
            try
            {
                var values=JsonSerializer.Deserialize<string[]>(clear)!;
                var script="(()=>{"+check+"const data="+JsonSerializer.Serialize(values)+
                    ";f.method='post';if(f.method!=='post')return false;u.value=data[0];p.value=data[1];f.requestSubmit(b);return true})()";
                return await core.ExecuteScriptAsync(script)=="true"?"Login enviado. Confira o jogo.":"Entrada manual necessária";
            }
            finally { CryptographicOperations.ZeroMemory(clear); }
        }
        return "Confira a sessão ou a verificação no jogo";
    }
}
