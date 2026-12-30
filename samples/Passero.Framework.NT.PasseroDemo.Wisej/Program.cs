using Passero.Framework.NT.PasseroDemo.Fixtures;
using System.Collections.Specialized;
using Wisej.Core;
using Wisej.Web;

namespace Passero.Framework.NT.PasseroDemo.WisejHost;

public static class Host
{
    public static void Main(string[] args)
    {
        // Match the Pubs host: use the managed NT report text/PDF backend off Windows.
        if (!OperatingSystem.IsWindows()) AppContext.SetSwitch("ReportViewerCore.NT.ManagedTextLayout", true);
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, WebRootPath = "./" });
        var app = builder.Build();
        app.Urls.Clear();
        app.Urls.Add("http://127.0.0.1:5190");
        app.UseWisej();
        app.UseFileServer();
        app.Run();
    }
}

public static class AppEntry
{
    // Local disposable fixture only; not a production authentication mechanism.
    public static void Main(NameValueCollection args)
    {
        var engine = Environment.GetEnvironmentVariable("PASSERO_DEMO_ORM") switch
        {
            "EF" => DemoOrmMode.EntityFrameworkCore,
            "Hybrid" => DemoOrmMode.Hybrid,
            _ => DemoOrmMode.Dapper
        };
        new LauncherForm(engine, Environment.GetEnvironmentVariable("PASSERO_DEMO_READER") == "1",
            Environment.GetEnvironmentVariable("PASSERO_DEMO_SMOKE") == "1").Show();
    }
}
