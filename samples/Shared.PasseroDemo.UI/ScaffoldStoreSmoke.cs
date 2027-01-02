#if WISEJ
using Wisej.Web;
using Passero.Framework.NT.Wisej;
using Passero.Framework.NT.PasseroDemo.WisejHost.Generated;
#else
using System.Windows.Forms;
using Passero.Framework.NT.WinFormsNT;
using Passero.Framework.NT.PasseroDemo.WinFormsNTHost.Generated;
#endif

namespace Passero.Framework.NT.PasseroDemo;

// Exercise the actual generated code, without modifying its designer or code-behind.
internal static class ScaffoldStoreSmoke
{
    internal static async Task ExerciseAsync(StoreForm form, PasseroSession session, bool reader)
    {
        static void Check(bool success, string message)
        {
            if (!success) throw new InvalidOperationException(message);
        }
        var result = await form.InitializeAsync(session);
        Check(result.Success, result.ResultMessage);
        var nav = form.Controls.OfType<DataNavigatorBar>().Single().Navigator;
        var id = form.Controls.OfType<TextBox>().Single(x => x.Name == "field_stor_id");
        var name = form.Controls.OfType<TextBox>().Single(x => x.Name == "field_stor_name");
        var vm = (ViewModel<Store>)nav.ActiveViewModel!;
        Check(vm.Count == 2 && vm.SessionContext == session.Context && id.ReadOnly, "Initial scaffolded editor");
        if (reader)
        {
            Check(name.ReadOnly && !nav.CanExecute(NavigationAction.New) && !nav.CanExecute(NavigationAction.Save),
                "Scaffold reader authorization");
            return;
        }
        (await nav.ExecuteWithResultAsync(NavigationAction.New)).ExecutionResult.ThrowIfFailed();
        Check(vm.AddNewState && id.Text == "" && name.Text == "" && !id.ReadOnly && !name.ReadOnly,
            "Scaffold New blank and key editing");
        id.Text = "F216";
        name.Text = "Generated store";
        Check(nav.HasPendingEditor, "Scaffold pending editor");
        (await nav.ExecuteWithResultAsync(NavigationAction.Save)).ExecutionResult.ThrowIfFailed();
        Check(vm.ModelItem?.stor_id == "F216" && id.ReadOnly && !nav.HasPendingEditor && !vm.IsDirty,
            "Scaffold Save and key protection");
        var repository = StoreRepository.Create(session);
        async Task<IReadOnlyList<Store>> ReadStoreAsync()
        {
            var read = await repository.QueryWithResultAsync(new(Filters: [new(nameof(Store.stor_id), "F216")]));
            read.ThrowIfFailed();
            Check(read.HasValue, "Scaffold typed query payload");
            return read.Value!;
        }
        Check((await ReadStoreAsync()).Single().stor_name == "Generated store",
            "Scaffold repository roundtrip");
        name.Text = "Discard this";
        (await nav.ExecuteWithResultAsync(NavigationAction.Undo)).ExecutionResult.ThrowIfFailed();
        Check(name.Text == "Generated store" && !nav.HasPendingEditor, "Scaffold Undo");
        name.Text = "Updated store";
        (await nav.ExecuteWithResultAsync(NavigationAction.Save)).ExecutionResult.ThrowIfFailed();
        Check((await ReadStoreAsync()).Single().stor_name == "Updated store",
            "Scaffold update");
        (await nav.ExecuteWithResultAsync(NavigationAction.Delete)).ExecutionResult.ThrowIfFailed();
        Check((await ReadStoreAsync()).Count == 0,
            "Scaffold delete");
    }
}
