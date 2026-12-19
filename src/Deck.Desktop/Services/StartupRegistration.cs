using Microsoft.Win32;
namespace Deck.Desktop.Services;
public static class StartupRegistration
{
    // Invoked only when the user explicitly changes the checkbox and saves.
    public static void Set(bool enabled)
    {
        using var key=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run",true);
        if(enabled) key.SetValue("PokeIdleDeck",$"\"{Environment.ProcessPath}\""); else key.DeleteValue("PokeIdleDeck",false);
    }
}
