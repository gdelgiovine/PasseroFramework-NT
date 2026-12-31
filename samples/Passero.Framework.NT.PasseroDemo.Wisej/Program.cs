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
        if (Environment.GetEnvironmentVariable("PASSERO_DEMO_SMOKE") == "1" &&
            Environment.GetEnvironmentVariable("PASSERO_DEMO_SCAFFOLD") == "1")
        {
            RunScaffoldSmoke(engine, Environment.GetEnvironmentVariable("PASSERO_DEMO_READER") == "1");
            return;
        }
        new LauncherForm(engine, Environment.GetEnvironmentVariable("PASSERO_DEMO_READER") == "1",
            Environment.GetEnvironmentVariable("PASSERO_DEMO_SMOKE") == "1").Show();
    }

    private static async void RunScaffoldSmoke(DemoOrmMode engine, bool reader)
    {
        DemoDatabase? db = null;
        PasseroSession? session = null;
        var form = new Generated.StoreForm();
        var status = form.Controls.OfType<Label>().Single(x => x.Name == "status");
        bool running = true;
        form.FormClosing += (_, e) => { if (running) e.Cancel = true; };
        form.FormClosed += async (_, _) =>
        {
            // Complete the native close/disposal before asynchronously releasing the owned session.
            await Task.Yield();
            try
            {
                form.Dispose();
                if (session is not null) await session.DisposeAsync();
            }
            finally { if (db is not null) await db.DisposeAsync(); }
        };
        form.Show();
        try
        {
            db = await DemoDatabase.CreateAsync();
            session = db.OpenSession(engine, reader);
            await ScaffoldStoreSmoke.ExerciseAsync(form, session, reader);
            status.Text = "PASS F21.4.6 generated Store editor";
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            status.Text = "Error: " + ex.Message;
        }
        finally { running = false; Application.Update(form); }
    }
}
