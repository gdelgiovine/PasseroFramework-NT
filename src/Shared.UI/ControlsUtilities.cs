using System.Drawing;
using System.Globalization;
#if WISEJ
using Wisej.Web;
namespace Passero.Framework.NT.Wisej;
#else
using System.Windows.Forms;
namespace Passero.Framework.NT.WinFormsNT;
#endif

/// <summary>Typed tree row. Parent identity is explicit; default(TKey) is a valid key.</summary>
public sealed record TreeItem<TKey> where TKey : notnull
{
    public TKey Key { get; }
    public string Text { get; }
    public bool HasParent { get; }
    public TKey ParentKey { get; }

    private TreeItem(TKey key, string text, bool hasParent, TKey parentKey)
    {
        Key = key;
        Text = text ?? throw new ArgumentNullException(nameof(text));
        HasParent = hasParent;
        ParentKey = parentKey;
    }

    public static TreeItem<TKey> Root(TKey key, string text) => new(key, text, false, default!);
    public static TreeItem<TKey> Child(TKey key, TKey parentKey, string text) => new(key, text, true, parentKey);
}

/// <summary>Portable subset of DEV ControlsUtilities; uses caller-owned native controls and typed data.</summary>
public static class ControlsUtilities
{
    /// <summary>Replace a tree with a validated snapshot. Reject duplicate keys, missing parents,
    /// cycles and excessive depth before changing the control. Node.Tag contains the typed key.</summary>
    public static void TreeViewLoad<TKey>(TreeView tree, IEnumerable<TreeItem<TKey>> items,
        int maxNodes = 10000, int maxDepth = 128) where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(items);
        if (maxNodes <= 0 || maxNodes > 100000) throw new ArgumentOutOfRangeException(nameof(maxNodes));
        if (maxDepth <= 0 || maxDepth > 256) throw new ArgumentOutOfRangeException(nameof(maxDepth));
        var all = items.Take(maxNodes + 1).ToArray();
        if (all.Length > maxNodes) throw new ArgumentException("Too many tree nodes.", nameof(items));
        var byKey = new Dictionary<TKey, TreeItem<TKey>>();
        var children = new Dictionary<TKey, List<TreeItem<TKey>>>();
        var roots = new List<TreeItem<TKey>>();
        foreach (var item in all)
        {
            ArgumentNullException.ThrowIfNull(item);
            if (!byKey.TryAdd(item.Key, item)) throw new ArgumentException("Duplicate tree node key.", nameof(items));
            if (!item.HasParent) roots.Add(item);
        }
        foreach (var item in all.Where(x => x.HasParent))
        {
            if (!byKey.ContainsKey(item.ParentKey)) throw new ArgumentException("Missing tree parent.", nameof(items));
            if (!children.TryGetValue(item.ParentKey, out var list)) children.Add(item.ParentKey, list = []);
            list.Add(item);
        }
        var queue = new Queue<(TreeItem<TKey> Item, int Depth)>(roots.Select(x => (x, 1)));
        int visited = 0;
        while (queue.TryDequeue(out var current))
        {
            if (current.Depth > maxDepth) throw new ArgumentException("Tree depth exceeds the limit.", nameof(items));
            visited++;
            if (children.TryGetValue(current.Item.Key, out var list))
                foreach (var child in list) queue.Enqueue((child, current.Depth + 1));
        }
        if (visited != all.Length) throw new ArgumentException("Tree contains a parent cycle.", nameof(items));

        var nodes = all.ToDictionary(x => x.Key, x => new TreeNode
        {
            Text = x.Text, Name = Convert.ToString(x.Key, CultureInfo.InvariantCulture) ?? "", Tag = x.Key
        });
        foreach (var item in all.Where(x => x.HasParent))
            nodes[item.ParentKey].Nodes.Add(nodes[item.Key]);
        tree.Nodes.Clear();
        foreach (var root in roots) tree.Nodes.Add(nodes[root.Key]);
    }

    public static TreeNode? GetTreeNodeByName(TreeNodeCollection nodes, string name)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        ArgumentNullException.ThrowIfNull(name);
        var pending = new Stack<TreeNode>();
        for (int i = nodes.Count - 1; i >= 0; i--) pending.Push(nodes[i]);
        while (pending.TryPop(out var node))
        {
            if (string.Equals(node.Name, name, StringComparison.Ordinal)) return node;
            for (int i = node.Nodes.Count - 1; i >= 0; i--) pending.Push(node.Nodes[i]);
        }
        return null;
    }

    /// <summary>Populate an unbound combo with typed choices, retaining no existing selection.</summary>
    public static void LoadChoices<T>(ComboBox comboBox, IEnumerable<ChoiceItem<T>> choices)
    {
        ArgumentNullException.ThrowIfNull(comboBox);
        ArgumentNullException.ThrowIfNull(choices);
        if (comboBox.DataSource is not null) throw new InvalidOperationException("Use an unbound ComboBox.");
        var snapshot = choices.ToArray();
        if (snapshot.Any(x => x is null)) throw new ArgumentException("Null choice.", nameof(choices));
        comboBox.Items.Clear();
        foreach (var choice in snapshot) comboBox.Items.Add(choice);
        comboBox.SelectedIndex = -1;
    }

    public static bool TryGetSelectedChoice<T>(ComboBox comboBox, out T value)
    {
        ArgumentNullException.ThrowIfNull(comboBox);
        if (comboBox.SelectedItem is ChoiceItem<T> choice)
        {
            value = choice.Value;
            return true;
        }
        value = default!;
        return false;
    }

    public static T? GetComboBoxSelectedItemData<T>(ComboBox comboBox) where T : class =>
        comboBox?.SelectedItem as T;

    [Flags]
    public enum ControlCenteringMode { None = 0, Horizontal = 1, Vertical = 2, Both = 3 }

    /// <summary>Center once in the parent client area; leave layout ownership with the caller.</summary>
    public static void CenterControlInParent(Control control, ControlCenteringMode mode = ControlCenteringMode.Both)
    {
        ArgumentNullException.ThrowIfNull(control);
        if ((mode & ~ControlCenteringMode.Both) != 0) throw new ArgumentOutOfRangeException(nameof(mode));
        if (control.Parent is not { } parent || mode == ControlCenteringMode.None) return;
        if (control.Dock != DockStyle.None) throw new InvalidOperationException("Docked controls are positioned by layout.");
        int x = mode.HasFlag(ControlCenteringMode.Horizontal) ? (parent.ClientSize.Width - control.Width) / 2 : control.Left;
        int y = mode.HasFlag(ControlCenteringMode.Vertical) ? (parent.ClientSize.Height - control.Height) / 2 : control.Top;
        control.Location = new Point(x, y);
    }
}
