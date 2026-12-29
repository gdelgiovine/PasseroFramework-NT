using System.Collections.Specialized;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Wisej.Core;
using Wisej.Web;

namespace Passero.Framework.NT.Wisej.RuntimeSmoke;

// This is a loopback-only automated test fixture, NOT an authentication example or production host.
public static class Host
{
    public static void Main(string[] args)
    {
#if F17_RDL
        // ReportViewerCore-NT uses Windows Uniscribe by default; opt into its
        // managed text/PDF backend before creating any reports on other OSes.
        if (!OperatingSystem.IsWindows())
            AppContext.SetSwitch("ReportViewerCore.NT.ManagedTextLayout", true);
#endif
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, WebRootPath = "./" });
        var app = builder.Build();
        app.Urls.Clear();
        app.Urls.Add("http://127.0.0.1:5187");
        app.UseWisej();
        app.UseFileServer();
        app.Run();
    }
}

public static class AppEntry
{
    public static void Main(NameValueCollection args)
    {
        bool capture = Environment.GetEnvironmentVariable("PASSERO_SMOKE_CAPTURE") == "1";
        new RuntimeSmokeForm(capture).Show();
    }
}

[Table("F17_ITEMS")]
public sealed class Item
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.None)] public int Id { get; set; }
    public int TenantId { get; set; }
    [Required] public string Description { get; set; } = "";
    public decimal Price { get; set; }
    public int Qty { get; set; }
    [NotMapped] public decimal Total => Price * Qty;
}

internal sealed class ScopePolicy : IDataAuthorizationPolicy
{
    public DataGrant? GetGrant(PasseroSessionContext identity, Type model, DataOperation operation)
        => identity.TenantId == "7" && model == typeof(Item) && operation is DataOperation.Read or DataOperation.Update
            ? new(false, [new RowScope(nameof(Item.TenantId), 7)]) : null;
}

