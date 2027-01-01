using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Passero.Framework.NT;

/// <summary>DEV business-system, object and member metadata. Names are descriptive, never authorization grants.</summary>
public static class BusinessAttributes
{
    [AttributeUsage(AttributeTargets.Class, Inherited = true, AllowMultiple = false)]
    public sealed class SystemNameAttribute(string name) : Attribute
    {
        public string Name { get; } = name ?? "";
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Property, Inherited = true, AllowMultiple = false)]
    public sealed class ObjectNameAttribute(string name, string description = "") : Attribute
    {
        public string Name { get; } = name ?? "";
        public string Description { get; } = description ?? "";
    }

    public sealed record Member(string PropertyName, string Name, string Description = "");
    public sealed record Object(string SystemName, string Name, string Description, IReadOnlyList<Member> Members);
    public sealed record BusinessNode(string Name, string FullPath, string Description,
        string? PropertyName, IReadOnlyList<BusinessNode> Children)
    {
        public bool IsProperty => PropertyName is not null;
    }

    /// <summary>Explicit opt-in reflection for an annotated model; no assembly scanning or property value reads.</summary>
    public static Object Describe<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>()
    {
        var type = typeof(T);
        var system = type.GetCustomAttribute<SystemNameAttribute>(true)
            ?? throw new ArgumentException("Model has no business system attribute.");
        var obj = type.GetCustomAttribute<ObjectNameAttribute>(true)
            ?? throw new ArgumentException("Model has no business object attribute.");
        var members = type.GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(p => p.GetIndexParameters().Length == 0)
            .Select(p => (Property: p, Attribute: p.GetCustomAttribute<ObjectNameAttribute>(true)))
            .Where(p => p.Attribute is not null)
            .Select(p => new Member(p.Property.Name, p.Attribute!.Name, p.Attribute!.Description)).ToArray();
        return new Object(system.Name, obj.Name, obj.Description, Array.AsReadOnly(members));
    }

    /// <summary>Build a read-only hierarchy from explicit descriptors (usable without reflection).</summary>
    public static BusinessNode BuildBusinessHierarchy(IEnumerable<Object> objects)
    {
        ArgumentNullException.ThrowIfNull(objects);
        static void Validate(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Contains('.'))
                throw new ArgumentException("Business names must be nonempty and cannot contain a dot.");
        }
        var groups = new Dictionary<string, List<BusinessNode>>(StringComparer.Ordinal);
        var paths = new HashSet<string>(StringComparer.Ordinal);
        foreach (var obj in objects)
        {
            ArgumentNullException.ThrowIfNull(obj);
            ArgumentNullException.ThrowIfNull(obj.Members);
            Validate(obj.SystemName);
            Validate(obj.Name);
            string objectPath = $"Root.{obj.SystemName}.{obj.Name}";
            if (!paths.Add(objectPath)) throw new ArgumentException("Duplicate business object path.");
            var children = new List<BusinessNode>();
            foreach (var member in obj.Members)
            {
                ArgumentNullException.ThrowIfNull(member);
                Validate(member.Name);
                ArgumentException.ThrowIfNullOrWhiteSpace(member.PropertyName);
                string memberPath = $"{objectPath}.{member.Name}";
                if (!paths.Add(memberPath)) throw new ArgumentException("Duplicate business member path.");
                children.Add(new(member.Name, memberPath, member.Description, member.PropertyName, []));
            }
            if (!groups.TryGetValue(obj.SystemName, out var group))
                groups.Add(obj.SystemName, group = []);
            group.Add(new(obj.Name, objectPath, obj.Description, null, children.AsReadOnly()));
        }
        return new("Root", "Root", "", null, Array.AsReadOnly(groups
            .Select(g => new BusinessNode(g.Key, $"Root.{g.Key}", "", null, g.Value.AsReadOnly())).ToArray()));
    }
}
