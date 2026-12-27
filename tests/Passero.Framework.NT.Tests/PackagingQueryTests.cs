using Passero.Framework.NT;
using Passero.Framework.NT.Sample;

internal static class PackagingQueryTests
{
    public static void Run()
    {
        var generated = EntityRuntime<Customer>.GetGenerated();
        var reflection = EntityMap<Customer>.Instance;
        var query = new QueryBuilder<Customer>().Where(Criterion.All(
            Criterion.In(nameof(Customer.Id), 1, 2),
            Criterion.Contains(nameof(Customer.Name), "x")))
            .Seek(10).Build();
        var item = new Customer { Id = 42, Name = "x" };
        foreach (var metadata in new IEntityMetadata<Customer>[] { generated, reflection })
        {
            var cursor = QueryBuilder<Customer>.Cursor(item, query, metadata);
            var expected = QueryBuilder<Customer>.Cursor(item, query);
            if (!cursor.After!.SequenceEqual(expected.After!))
                throw new Exception("F21 cursor parity");
            var spec = query with { Keyset = cursor };
            var portable = QueryCompiler<Customer>.ForEntity(spec, metadata);
            var legacy = QueryCompiler<Customer>.ForEntity(spec);
            var a = new List<object>();
            var b = new List<object>();
            string Sql(CompiledQuery c, List<object> values) =>
                QueryCompiler<Customer>.Render(c.Predicate, n => n, value =>
                { values.Add(value); return "p" + values.Count; }, reflection.Property);
            if (!portable.Sorts.SequenceEqual(legacy.Sorts) || Sql(portable, a) != Sql(legacy, b) ||
                !a.SequenceEqual(b)) throw new Exception("F21 QBE parity");
        }
        Console.WriteLine("PASS F21 generated/reflection QBE parity");
    }
}
