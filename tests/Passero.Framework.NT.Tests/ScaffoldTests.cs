using Passero.Framework.NT;
using Passero.Framework.NT.PasseroDemo;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

internal static class ScaffoldTests
{
    internal static void Run()
    {
        foreach (var platform in Enum.GetValues<ScaffoldPlatform>())
        {
            var options = new ScaffoldOptions(platform, "Example.Editors");
            var result = FormScaffolder.Generate<ScaffoldExample>(options);
            var generated = FormScaffolder.Generate(options, EntityRuntime<ScaffoldExample>.GetGenerated());
            var reflection = FormScaffolder.Generate(options, EntityMap<ScaffoldExample>.Instance);
            Check(result.Files.SequenceEqual(generated.Files) && result.Files.SequenceEqual(reflection.Files), "Metadata parity");
            Check(result.Files.Count == 5 && result.Warnings.Count == 1, "Scaffold contents and unsupported binary warning");
            var form = result.Files.Single(x => x.Name == "ScaffoldExampleForm.cs").Content;
            var designer = result.Files.Single(x => x.Name.EndsWith(".Designer.cs")).Content;
            Check(form.Contains("public ScaffoldExampleForm() => InitializeComponent();") &&
                form.Contains("InitializeAsync(PasseroSession session") && form.Contains("LoadWithResultAsync(ct: ct)") &&
                form.Contains("MarkEditorPending") && form.Contains("RequiresReconciliation") &&
                form.Contains("BindCheck(field_Active") && form.Contains("BindText(field_NullableFlag"), "Runtime wiring and guards");
            Check(designer.Contains("field_Name.MaxLength = 32;") && designer.Contains("field_Id.ReadOnly = true;") &&
                designer.Contains("field_Version.ReadOnly = true;") && !designer.Contains("field_Binary") &&
                designer.Contains("DataPropertyName = nameof(Entity.@Name)") && !designer.Contains("LoadWithResultAsync") &&
                !designer.Contains("PasseroSession") && !designer.Contains("#if"), "Designer-only static layout and correct model member");
            Check(designer.Contains(platform == ScaffoldPlatform.Wisej ? "using Wisej.Web;" : "using System.Windows.Forms;"), "Platform imports");
            Check(result.Files.Single(x => x.Name.EndsWith(".props")).Content.Contains("DependentUpon=\"ScaffoldExampleForm.cs\""), "Project metadata");
            var root = Path.Combine(Path.GetTempPath(), "passero-scaffold-" + Guid.NewGuid().ToString("N"));
            try
            {
                result.WriteNewFiles(root);
                foreach (var file in result.Files)
                    Check(File.ReadAllText(Path.Combine(root, file.Name)) == file.Content, "Written content");
                File.WriteAllText(Path.Combine(root, result.Files[0].Name), "customer customization");
                try { result.WriteNewFiles(root); throw new Exception("Expected existing file rejection"); }
                catch (IOException) { }
                Check(File.ReadAllText(Path.Combine(root, result.Files[0].Name)) == "customer customization", "Never overwrite");
            }
            finally { Directory.Delete(root, true); }
        }
        foreach (var invalid in new[] { "../bad", "X;malicious", "a/b", "CON" })
        {
            try { FormScaffolder.Generate<ScaffoldExample>(new(ScaffoldPlatform.Wisej, "Example", invalid)); throw new Exception("Expected invalid name"); }
            catch (ArgumentException) { }
        }
        // Build/CI compiles the actual generated sources inside the owning UI projects.
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "samples", "Passero.Framework.NT.PasseroDemo.Wisej")))
            directory = directory.Parent;
        if (directory is not null) VerifyDemo(directory.FullName);
        Console.WriteLine("PASS F21.4.6 deterministic scaffolding, platform templates, metadata parity and no overwrite");
    }

    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException(message);
    }

    internal static void Demo(string root, bool verify)
    {
        foreach (var platform in Enum.GetValues<ScaffoldPlatform>())
        {
            var suffix = platform == ScaffoldPlatform.Wisej ? "Wisej" : "WinFormsNT";
            var directory = Path.Combine(root, "samples", "Passero.Framework.NT.PasseroDemo." + suffix, "Generated");
            var scaffold = FormScaffolder.Generate<Store>(new(platform, "Passero.Framework.NT.PasseroDemo." + suffix + "Host.Generated"));
            if (!verify) scaffold.WriteNewFiles(directory);
            else foreach (var file in scaffold.Files)
                Check(File.ReadAllText(Path.Combine(directory, file.Name)).Replace("\r\n", "\n") == file.Content, $"Generated demo drift: {suffix}/{file.Name}");
        }
    }

    private static void VerifyDemo(string root) => Demo(root, true);
}

[GenerateEntityMetadata, Table("TEST_SCAFFOLD")]
public sealed class ScaffoldExample
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)] public int Id { get; set; }
    [MaxLength(32), Column("display name")] public string Name { get; set; } = "";
    public bool Active { get; set; }
    public bool? NullableFlag { get; set; }
    [Precision(10, 2)] public decimal? Amount { get; set; }
    [ConcurrencyCheck] public long Version { get; set; }
    public byte[]? Binary { get; set; }
    [NotMapped] public string Extra { get; set; } = "";
}
