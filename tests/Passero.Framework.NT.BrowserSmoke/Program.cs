using System.Windows.Forms;

namespace Passero.BrowserSmoke;

internal static class Program
{
    public static async Task Main()
    {
        if (!OperatingSystem.IsBrowser()) throw new PlatformNotSupportedException("Browser required.");
        await Application.RunAsync(new BrowserForm());
    }
}
