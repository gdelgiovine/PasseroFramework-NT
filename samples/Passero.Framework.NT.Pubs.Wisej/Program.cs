using System.Collections.Specialized;
using Wisej.Core;
using Wisej.Web;

namespace Passero.Framework.NT.Pubs.WisejHost;

public static class Host
{
    public static void Main(string[] args)
    {
        if (!OperatingSystem.IsWindows()) AppContext.SetSwitch("ReportViewerCore.NT.ManagedTextLayout", true);
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, WebRootPath = "./" });
        var app = builder.Build();
        app.Urls.Clear();
        app.Urls.Add("http://127.0.0.1:5189");
        app.UseWisej();
        app.UseFileServer();
        app.Run();
    }
}

public static class AppEntry
{
    // Localhost fixture only; no external authentication endpoint.
    public static async void Main(NameValueCollection args)
    {
        PubsDatabase? db = null;
        PubsForm? form = null;
        try
        {
            db = await PubsDatabase.CreateAsync();
            var engine = Environment.GetEnvironmentVariable("PASSERO_PUBS_ORM") == "EF"
                ? OrmEngine.EntityFrameworkCore : OrmEngine.Dapper;
            var readOnly = Environment.GetEnvironmentVariable("PASSERO_PUBS_READER") == "1";
            form = new PubsForm(db, engine, readOnly, Environment.GetEnvironmentVariable("PASSERO_PUBS_SMOKE") == "1");
            form.Show();
            await form.InitializeAsync();
            Application.Update(form);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            if (form is not null) { await form.ShutdownAsync(); form.Close(); }
            else if (db is not null) await db.DisposeAsync();
            new Form { Text = "Pubs initialization failed", Width = 480, Height = 140 }.Show();
        }
    }
}
