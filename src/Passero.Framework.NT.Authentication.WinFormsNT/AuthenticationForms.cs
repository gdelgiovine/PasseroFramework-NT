using System.Drawing;
using Passero.Framework.NT.Authentication;
using System.Windows.Forms;

namespace Passero.Framework.NT.Authentication.WinFormsNT;

/// <summary>Local DEV sign-in and optional host-provided federated challenges.
/// The host owns the authenticated scope after a successful callback and revokes it on logout.</summary>
public sealed class AuthenticationLoginForm : Form
{
    private readonly TextBox user = new() { MaxLength = 512 };
    private readonly TextBox password = new() { PasswordChar = '*', MaxLength = 1024 };
    private readonly Label status = new() { Text = "" };
    private readonly Func<string,string,HostAuthorizationScope>? authenticate;
    private readonly Action<HostAuthorizationScope>? signedIn;
    private bool busy;

    public AuthenticationLoginForm() : this(null,null) { }
    public AuthenticationLoginForm(Func<string,string,HostAuthorizationScope>? authenticate,
        Action<HostAuthorizationScope>? signedIn, Action? microsoft = null, Action? google = null, Action? guest = null)
    {
        this.authenticate = authenticate; this.signedIn = signedIn;
        Text = "Sign in"; ClientSize = new Size(420,280);
        Add(new Label { Text="User name" },16,18,120,24);
        Add(user,150,18,250,27);
        Add(new Label { Text="Password" },16,55,120,24);
        Add(password,150,55,250,27);
        var login = new Button { Text="Sign in", Enabled=authenticate != null && signedIn != null };
        Add(login,150,96,110,30);
        login.Click += (_,_) => Login();
        Add(status,16,134,384,44);
        if (microsoft != null) AddChallenge("Microsoft",16,microsoft);
        if (google != null) AddChallenge("Google",205,google);
        if (guest != null)
        {
            var button = new Button { Text="Continue as guest" };
            Add(button,16,226,180,30);
            button.Click += (_,_) => { password.Text=""; try { guest(); Close(); } catch { status.Text="Guest access unavailable."; } };
        }
    }
    private void Add(Control control,int x,int y,int w,int h)
    { control.Bounds = new Rectangle(x,y,w,h); Controls.Add(control); }
    private void AddChallenge(string title,int x,Action action)
    {
        var button = new Button { Text=title };
        Add(button,x,185,180,30);
        button.Click += (_,_) => { password.Text=""; try { action(); } catch { status.Text="Sign-in unavailable."; } };
    }
    private void Login()
    {
        if (busy || authenticate == null || signedIn == null) return;
        busy = true;
        HostAuthorizationScope? scope = null;
        try
        {
            scope = authenticate(user.Text,password.Text);
            if (!scope.IsActive) throw new PasseroAuthorizationException();
            password.Text = "";
            signedIn(scope); // transfer only on success
            scope = null;
            Close();
        }
        catch { status.Text = "Sign-in failed."; password.Focus(); }
        finally { password.Text = ""; scope?.Dispose(); busy = false; }
    }
}

/// <summary>DEV user / role / group administration adapted to runtime-built native forms.
/// Every event uses the authorization-checking facade. No credential hashes are displayed.</summary>
public sealed class AuthenticationAdministrationForm : Form
{
    private readonly AuthorizedAuthenticationUserStore? store;
    private readonly ListBox users = new(), roles = new(), groups = new();
    private readonly TextBox userName = new(), roleIds = new(), groupIds = new(),
        password = new() { PasswordChar='*', MaxLength=1024 },
        roleId = new(), roleName = new(), groupId = new(), groupName = new(), groupRoles = new();
    private readonly CheckBox enabled = new() { Text="Enabled",Checked=true }, locked = new() { Text="Locked" };
    private readonly Label status = new();
    private bool loading;

    public AuthenticationAdministrationForm() : this(null) { }
    public AuthenticationAdministrationForm(AuthorizedAuthenticationUserStore? store)
    {
        this.store = store; Text = "Users, roles and groups"; ClientSize = new Size(790,480);
        var tabs = new TabControl { Bounds=new Rectangle(12,12,766,410) };
        Controls.Add(tabs);
        var u = new TabPage { Text="Users" }; var r = new TabPage { Text="Roles" }; var g = new TabPage { Text="Groups" };
        tabs.TabPages.Add(u); tabs.TabPages.Add(r); tabs.TabPages.Add(g);
        Add(u,users,12,12,245,323);
        Field(u,"User name",userName,14); Field(u,"Roles (; separated)",roleIds,51);
        Field(u,"Groups (; separated)",groupIds,88); Field(u,"New password",password,125);
        Add(u,enabled,280,164,130,28); Add(u,locked,450,164,130,28);
        Command(u,"Save",280,200,() => {
            var old = store!.GetUser(userName.Text);
            store.SaveUser(new AuthenticationUserInfo { UserName=userName.Text,Roles=Split(roleIds.Text),
                Groups=old?.IsBuiltIn == true ? old.Groups : Split(groupIds.Text),Enabled=enabled.Checked,Lockout=locked.Checked });
            if (old?.IsBuiltIn == true) store.SetUserStatus(userName.Text,enabled.Checked,locked.Checked);
        });
        Command(u,"Delete",390,200,() => store!.DeleteUser(userName.Text));
        Command(u,"Set password",280,238,() => { try { store!.SetUserPassword(userName.Text,password.Text); } finally { password.Text=""; } });
        Add(r,roles,12,12,245,323); Field(r,"Role ID",roleId,14); Field(r,"Name",roleName,51);
        Command(r,"Save",280,100,() => store!.SaveRole(new SecurityRoleDefinition { Id=roleId.Text,Name=roleName.Text }));
        Command(r,"Delete",390,100,() => store!.DeleteRole(roleId.Text));
        Add(g,groups,12,12,245,323); Field(g,"Group ID",groupId,14); Field(g,"Name",groupName,51);
        Field(g,"Roles (; separated)",groupRoles,88);
        Command(g,"Save",280,140,() => store!.SaveGroup(new SecurityGroupDefinition { Id=groupId.Text,Name=groupName.Text,Roles=Split(groupRoles.Text).ToList() }));
        Command(g,"Delete",390,140,() => store!.DeleteGroup(groupId.Text));
        Add(this,status,12,430,760,34);
        users.SelectedIndexChanged += (_,_) => SelectUser();
        roles.SelectedIndexChanged += (_,_) => SelectRole();
        groups.SelectedIndexChanged += (_,_) => SelectGroup();
        if (store != null) Run(Reload);
    }
    private static void Add(Control parent,Control child,int x,int y,int w,int h)
    { child.Bounds=new Rectangle(x,y,w,h); parent.Controls.Add(child); }
    private static void Field(Control parent,string label,TextBox box,int y)
    { Add(parent,new Label { Text=label },280,y,155,27); Add(parent,box,442,y,285,27); }
    private void Command(Control parent,string label,int x,int y,Action action)
    {
        var button = new Button { Text=label,Enabled=store != null };
        Add(parent,button,x,y,label == "Set password" ? 140 : 100,30);
        button.Click += (_,_) => Run(() => { action(); Reload(); });
    }
    private void Run(Action action)
    {
        if (store == null || loading) return;
        try { action(); status.Text=""; }
        catch (UnauthorizedAccessException) { ClearLists(); status.Text="Access denied. Sign in again."; }
        catch { status.Text="The operation could not be completed."; }
        finally { password.Text=""; }
    }
    private static string[] Split(string text) => text.Split(';',StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    private void ClearLists()
    {
        loading=true;
        try
        {
            users.Items.Clear(); roles.Items.Clear(); groups.Items.Clear();
            userName.Text=roleIds.Text=groupIds.Text=roleId.Text=roleName.Text=groupId.Text=groupName.Text=groupRoles.Text="";
        }
        finally { loading=false; }
    }
    private void Reload()
    {
        var u=store!.GetUsers(); var r=store.GetRoles(); var g=store.GetGroups();
        ClearLists(); loading=true;
        try
        {
            foreach (var x in u) users.Items.Add(x.UserName);
            foreach (var x in r) roles.Items.Add(x.Id);
            foreach (var x in g) groups.Items.Add(x.Id);
        }
        finally { loading=false; }
    }
    private void SelectUser() => Run(() =>
    {
        if (users.SelectedItem is not string id) return;
        var x=store!.GetUser(id); if (x==null) return;
        userName.Text=x.UserName; roleIds.Text=string.Join(";",x.Roles); groupIds.Text=string.Join(";",x.Groups);
        enabled.Checked=x.Enabled; locked.Checked=x.Lockout;
    });
    private void SelectRole() => Run(() =>
    {
        if (roles.SelectedItem is not string id) return;
        var x=store!.GetRoles().FirstOrDefault(r=>r.Id==id); if(x==null)return;
        roleId.Text=x.Id; roleName.Text=x.Name;
    });
    private void SelectGroup() => Run(() =>
    {
        if (groups.SelectedItem is not string id) return;
        var x=store!.GetGroups().FirstOrDefault(g=>g.Id==id); if(x==null)return;
        groupId.Text=x.Id; groupName.Text=x.Name; groupRoles.Text=string.Join(";",x.Roles);
    });
}
