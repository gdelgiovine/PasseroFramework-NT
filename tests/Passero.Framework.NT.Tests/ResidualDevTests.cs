using Passero.Framework.NT;

internal static class ResidualDevTests
{
    internal static void Run()
    {
        static void Check(bool success, string message)
        {
            if (!success) throw new Exception("F21.4.8.7: " + message);
        }
        static void Reject(Action action)
        {
            try { action(); }
            catch (ArgumentException) { return; }
            throw new Exception("F21.4.8.7 expected ArgumentException.");
        }
        Check(StringListHelper.ConvertToList(" a; ;b,, c ").SequenceEqual(new[] { "a", "b", "c" }), "trimmed DEV string list");
        Check(StringListHelper.ConvertToList(null).Count == 0 &&
            StringListHelper.ConvertToString(new[] { "a", "b" }) == "a,b", "list round trip");
        Check(CodeSequence.Next("AZ-99") == "BA-00" && CodeSequence.Next("Z9") == "A0", "carry and wrap");
        Check(CodeSequence.Next("FIX-A9", "FFFFA0") == "FIX-B0", "fixed positions");
        Reject(() => CodeSequence.Next("AB", "0A"));
        Reject(() => CodeSequence.Next("AB", "A"));
        var model = BusinessAttributes.Describe<Invoice>();
        Check(model.SystemName == "Sales" && model.Members.Count == 1 && model.Members[0].PropertyName == nameof(Invoice.Total), "DEV attribute discovery");
        var root = BusinessAttributes.BuildBusinessHierarchy(new[] { model });
        var field = root.Children.Single().Children.Single().Children.Single();
        Check(field.FullPath == "Root.Sales.Invoice.Amount" && field.IsProperty && field.Description == "Invoice total", "business tree");
        Reject(() => BusinessAttributes.BuildBusinessHierarchy(new[] { model, model }));
        Reject(() => BusinessAttributes.BuildBusinessHierarchy(new[] { model with { Name = "bad.path" } }));
        Console.WriteLine("PASS F21.4.8.7 DEV string/sequence and business metadata");
    }

    [BusinessAttributes.SystemName("Sales"), BusinessAttributes.ObjectName("Invoice")]
    private sealed class Invoice
    {
        [BusinessAttributes.ObjectName("Amount", "Invoice total")]
        public decimal Total { get; set; }
        public string Unannotated { get; set; } = "";
    }
}
