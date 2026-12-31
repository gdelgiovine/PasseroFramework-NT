#if WISEJ
using Wisej.Web;
namespace Passero.Framework.NT.Wisej;
#else
using System.Windows.Forms;
namespace Passero.Framework.NT.WinFormsNT;
#endif

/// <summary>Find editable cells without changing selection, ending edits or writing data.</summary>
public static class GridEditorNavigation
{
    /// <summary>Traverse visible columns in display order, skipping hidden/read-only cells and new-row placeholders.
    /// Use (-1, -1) to start at the first (or last when backwards) cell. No wrap at the end.</summary>
    public static DataGridViewCell? FindNextEditableCell(DataGridView grid, int row, int column, bool backwards = false)
    {
        ArgumentNullException.ThrowIfNull(grid);
        var columns = grid.Columns.Cast<DataGridViewColumn>().OrderBy(c => c.DisplayIndex).ToArray();
        bool start = row == -1 && column == -1;
        if (!start && (row < 0 || row >= grid.Rows.Count || column < 0 || column >= grid.Columns.Count))
            throw new ArgumentOutOfRangeException(nameof(row), "The cursor must identify a grid cell or (-1, -1).");
        if (grid.ReadOnly || columns.Length == 0) return null;
        int direction = backwards ? -1 : 1;
        int r = start ? (backwards ? grid.Rows.Count - 1 : 0) : row;
        int c = start ? (backwards ? columns.Length - 1 : 0) :
            Array.FindIndex(columns, x => x.Index == column) + direction;
        for (; r >= 0 && r < grid.Rows.Count; r += direction)
        {
            var current = grid.Rows[r];
            if (current.Visible && !current.IsNewRow && !current.ReadOnly)
                for (; c >= 0 && c < columns.Length; c += direction)
                {
                    var candidate = columns[c];
                    if (!candidate.Visible || candidate.ReadOnly) continue;
                    var cell = current.Cells[candidate.Index];
                    if (!cell.ReadOnly) return cell;
                }
            c = backwards ? columns.Length - 1 : 0;
        }
        return null;
    }
}
