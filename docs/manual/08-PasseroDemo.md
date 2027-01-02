# PasseroDemo: end-to-end application manual

## Why this application exists

PasseroDemo is a real reference application for the common business-development patterns rather than an isolated binding toy. It supplies the shared application models and operations, fixture composition and two platform-native presentations. It is intended as a learning and regression environment, not production authentication, licensing, schema migration or data administration software. It uses disposable synthetic data. The earlier Pubs hosts remain separate regressions.

| Project area | Responsibility |
|---|---|
| Passero.Framework.NT.PasseroDemo | Portable models, edit composition, master/detail relationships, lookup and application services |
| Passero.Framework.NT.PasseroDemo.Fixtures | Fresh fixture/schema, scoped roles and factory configuration |
| Passero.Framework.NT.PasseroDemo.Wisej | Wisej.NET runtime entry point and physical native form/designer files |
| Passero.Framework.NT.PasseroDemo.WinFormsNT | WinForms-NT runtime entry point, physical form/designer files and headless smoke |
| Shared.PasseroDemo.UI | Platform-shared runtime editor glue; not shared physical form designers |

The [quickstart](../F21.3-Quickstart.md) contains exact commands to launch the default, EF, Hybrid and reader modes, and the optional report engine build. The fixture automatically creates a fresh local SQLite database. Run these samples independently of your development or production databases.

## The domain and schema

Twelve mapped editable tables demonstrate identity, composite keys, fields with aliases, nullable values, dates, numeric precision, binary data and relationships. The model names describe publisher, author, title, title-author link, royalty schedule, store, sales header/detail, publisher information, discounts, jobs and employee. The sales example uses salesmaster and salesdetails rather than the old sales table without a reliable primary key. The title ID size is normalized consistently across FK columns and jobs.job_id uses Int32 to fit supported generated identities. The schema deliberately omits an old unmapped Store.mcode property. These are explicit demo design choices, not migrations of an existing legacy database.

| Entity/table | Typical role |
|---|---|
| publishers | Standalone CRUD and publisher lookup |
| authors | Standalone CRUD and author lookup |
| titles | Master of title-author and royalty screens; optional RDL listing |
| titleauthor | Composite-key link to title and author |
| roysched | Royalty schedule scoped to title |
| stores | Store lookup for sales |
| salesmaster | Sales header and generated identity |
| salesdetails | Lines scoped to persisted header, title/price lookup |
| pub_info | Publisher-related data including binary logo |
| discounts | Additional fixture entity |
| jobs | Job identity and level boundaries |
| employee | Additional relational model including job information |

Schema scripts in the fixtures' Schema directory are fresh-database scripts for SQLite, SQL Server, PostgreSQL, MySQL and Oracle. Run only on an isolated fresh schema/database; they are not migration or DROP logic for existing Pubs or customer data. All four LIVE databases execute the actual scripts and run the portable application tests, including the MySQL unsigned byte columns and PostgreSQL UTC date handling. Interactive runtime UI hosts default to disposable SQLite; LIVE non-SQLite graphical interaction is not claimed.

## Walkthrough A: publisher and author CRUD

Open Publishers or Authors. Inspect the committed list and the detail form. Navigate to a row with First/Last or select it through the grid. The current row's key and values appear in the independently bound edit form. Select New and verify the input values reset to default, not the values of the last row. Enter an allowed valid unique record. Save and observe that the grid changes only after commit; the persisted record is represented by committed values. Use Undo while editing to restore the previous snapshot, and with an uncommitted New to discard it.

Reopen Find and construct typed criteria. Search previews matching rows. Apply narrows the editor only when its pending state allows it. Refresh reloads current criteria; to remove them explicitly choose a new unfiltered query. Delete a disposable test row only after resolving dirty input and following the application confirmation flow. When role is reader, query and navigation remain subject to policy; persistence commands must not succeed. The role demonstration also tests direct persistence rejection, rather than only disabling buttons.

In code, observe the native per-platform designer and application runtime initialization separately: button/control fields and layout are not constructed by the database layer. The portable editor composition remains the same with a different factory. This is the recommended structure for a new independent entity form.

## Walkthrough B: TitleAuthors and Royalty

Both master/detail forms use Title as master; TitleAuthors links author rows and Royalty displays royalty schedules. Open either form. The master is initially active, and the details are filtered by the persisted title key. Changing master selection changes detail scope; if loading is incomplete, the detail is not presented as synchronized. Enter a detail row through the detail pane and select New: the persisted master key is inherited and locked. Use the author QBE selection where applicable; acceptance supplies the permitted typed key, cancel changes nothing. Save the detail through the one shared toolbar. Test Undo and navigation while a detail is dirty. A dirty detail prevents silently moving master or switching active editor.

The coordinator owns relationship scope; a detail query cannot simply reset the entire repository. Detail Find uses scoped selection, not direct Load. When returning from a master Find, refresh details before resuming the linked editor. Each form contains independent native input and committed grid sources for both models, but only one multi-context navigator. This pattern avoids duplicate toolbars and conflicting command ownership.

## Walkthrough C: sales and atomic duplication

Open Sales. The sales header has a generated identifier; lines are related to the complete persisted header key. Create a header and Save before ordinary detail New. A generated ID is not a user-editable value. Select the detail and create a new line. Its header FK is inherited. Search for a title using QBE, select a row and inspect the staged title and price mapping. Because price capture represents the New sale line, the example does not automatically reprice existing historical sales. Cancel lookup or Undo to verify no unintended values were persisted.

Change a line, then attempt to change the master without resolving edits. The normal navigation guards prevent that. Save or Undo explicitly, then navigate and observe synchronized details. Verify conversion validation for numeric/date text and the calculated status messages. Delete a disposable line; deleting a header with children requires application/database rules and explicit ordering, not hidden automatic cascade.

The separate atomic copy action duplicates the selected committed header and one committed line using a single local Unit of Work with dependent generated-key propagation. It is deliberately distinct from normal Save and does not copy an external store-order reference or all rows. It first requires coherent clean inputs, then queues the new header and dependent line, commits once, and reloads the affected contexts after commit. If an operation fails or authorization is denied, the entire unit rolls back. No retry is inferred for an ambiguous commit. Inspect the portable application source and tests to see this behavior without any graphical controls.

## Walkthrough D: Find, lookups and reports

Open a master or standalone Find dialog with a filter. Use both the criteria grid and nested query builder; run Search and inspect the preview before Apply. Use a single selection in a publisher/author/store lookup and confirm that accepting the selected row changes only the authorized editor buffer. Cancel leaves it untouched. The test-specific exact lookup path is also retained for regression. Print/report uses QBEReport with the current query scope; preview/export are read-only and do not save dirty edits. Standard reports use the portable encoded HTML table renderer; optional Titles reporting uses the existing RDL engine and platform presenters.

## Walkthrough E: change ORM without changing the form

Launch the same application with the EF option and repeat the previous workflows, then with Hybrid. The hybrid fixture routes selected models such as Author, Title and Salesdetail through EF, and other models through Dapper. The exposed ViewModel, editor, navigation, validation, query and report contracts remain the same. In the atomic Sales action, a generated header key produced through one route can feed a dependent line through the other route in one transaction. See the [Hybrid ORM guide](../F21.3.1-Hybrid-ORM.md) for precise routing/transaction composition and five DBMS verification.

This is why the composition root owns the factory choice: a form need not branch on ORM when calling AddNew, Save, Find or a typed lookup. Hybrid is not an implicit runtime fallback from an unsuccessful write; a model route is fixed when configuring the factory. Testing both engines and Hybrid catches provider-specific errors that a SQLite-only demo can hide.

## How to use the demonstration as a development template

- Choose a single entity with a stable key and full annotations, and implement/test its repository/model contract first.
- Add a native designer form for the chosen host, keeping the runtime session/editor code separate and using two binding sources.
- Introduce the standard navigator and validation adapter, then test blank New, Undo, dirty navigation and close.
- Add exact lookup and typed QBE as independent read/selection workflows.
- For a related model, introduce a coordinator and a single non-generic navigator with explicit activation and follow-up refresh.
- Use an explicit Unit of Work for any business action that needs atomicity across records.
- Add a report catalog and renderer/presenter only after authorized datasets and scope are clear.
- Exercise editor/reader roles, both standalone routes and mixed routes where intended; test actual DBMS and target runtime.

The application source, not a pasted fragment of a designer, is the executable reference. See [shared application](../../samples/Passero.Framework.NT.PasseroDemo), [fixtures](../../samples/Passero.Framework.NT.PasseroDemo.Fixtures), [Wisej host](../../samples/Passero.Framework.NT.PasseroDemo.Wisej), [WinForms-NT host](../../samples/Passero.Framework.NT.PasseroDemo.WinFormsNT) and [shared UI](../../samples/Shared.PasseroDemo.UI). Historical implementations and validated changes are traceable in [simple CRUD](../F19.2.4-PasseroDemo-CRUD.md), [Master/Detail](../F19.2.5-PasseroDemo-MasterDetail.md) and [QBE/Reporting](../F19.2.6-PasseroDemo-QBE-Reporting.md); the current mixed ORM evidence supersedes the older standalone-only baseline.

## F22.1.8 — Pubs end-to-end laboratory

Use a disposable local database or the existing demo initializer. Run from the checkout root and do not point demo scripts at a production database. Start with Dapper, repeat with EF Core, then use the separate PasseroDemo Hybrid configuration (the smaller Pubs hosts expose Dapper/EF only). Compare the same record selection, validation, master/detail edit, QBE results and report; do not compare only screenshots.

### D01 — WinForms-NT Pubs form composition

Use the actual Pubs sample project and sibling designer. Constructor wiring uses the initialized sample repositories.

[Original source at 0.31.0, lines 22–57](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/samples/Passero.Framework.NT.Pubs.WinFormsNT/PubsForm.cs#L22-L57). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
public PubsForm()
{
    InitializeComponent();
}

public PubsForm(PubsDatabase db, OrmEngine engine, bool readOnly, bool smoke = false) : this()
{
    _db = db; _engine = engine; _readOnly = readOnly;
    Text = "PasseroFramework-NT | Pubs | " + engine + (readOnly ? " | Reader" : " | Editor");
    _window = EditSession.OpenAuthenticated(DemoPolicy.Principal(readOnly), new DemoPolicy(), a => db.Factory(engine, a));
    _publishers = new(_window, PubsQueries.Publishers, readOnly, ShowQbe, SetStatus, _publishersTab, _publishersGrid, _publishersError);
    _titles = new(_window, PubsQueries.Titles, readOnly, ShowQbe, SetStatus, _titlesTab, _titlesGrid, _titlesError);
    _sales = new(_window, PubsQueries.Sales, readOnly, ShowQbe, SetStatus, _salesTab, _salesGrid, _salesError);
    _publishers.TextField(_publishersPublisherIdBox, "Publisher ID", p => p.pub_id, (p,v) => p.pub_id = v);
    _publishers.TextField(_publishersNameBox, "Name", p => p.pub_name, (p,v) => p.pub_name = v);
    _publishers.TextField(_publishersCityBox, "City", p => p.city, (p,v) => p.city = v);
    _publishers.TextField(_publishersStateBox, "State", p => p.state, (p,v) => p.state = v);
    _publishers.TextField(_publishersCountryBox, "Country", p => p.country, (p,v) => p.country = v);
    _titles.TextField(_titlesTitleIdBox, "Title ID", p => p.title_id, (p,v) => p.title_id = v);
    _titles.TextField(_titlesTitleBox, "Title", p => p.title, (p,v) => p.title = v);
    _titles.TextField(_titlesPublisherIdBox, "Publisher ID", p => p.pub_id, (p,v) => p.pub_id = v);
    _titles.TextField(_titlesCategoryBox, "Category", p => p.type, (p,v) => p.type = v);
    _titles.NumberField(nameof(Title.price), _titlesPriceBox, "Price", p => p.price, (p,v) => p.price = v, decimal.Parse);
    _titles.NumberField(nameof(Title.ytd_sales), _titlesYtdSalesBox, "YTD sales", p => p.ytd_sales, (p,v) => p.ytd_sales = v, int.Parse);
    _sales.TextField(_salesStoreIdBox, "Store ID", p => p.stor_id, (p,v) => p.stor_id = v);
    _sales.TextField(_salesOrderBox, "Order", p => p.ord_num, (p,v) => p.ord_num = v);
    _sales.TextField(_salesTitleIdBox, "Title ID", p => p.title_id, (p,v) => p.title_id = v);
    _sales.NumberField(nameof(Sale.qty), _salesQuantityBox, "Quantity", p => p.qty, (p,v) => p.qty = v, int.Parse);
    _sales.TextField(_salesTermsBox, "Terms", p => p.payterms, (p,v) => p.payterms = v);
    _addCatalogue.Visible = !readOnly;
    ConfigureReporting();
    _titlesReport.Visible = _reportFactory is not null;
    _testActions.Visible = smoke;
    _normalStatus.Visible = !smoke;
    FormClosing += Closing;
}
```

**Expected outcome:** Master/detail binding and the navigator use the sample's actual models.

**Run:** `dotnet run --project samples/Passero.Framework.NT.Pubs.WinFormsNT -c Release -- --smoke` (repeat with `--smoke --ef`).

### D02 — Wisej Pubs form composition

Use the actual Wisej Pubs project, with its host and sibling designer.

[Original source at 0.31.0, lines 22–65](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/samples/Passero.Framework.NT.Pubs.Wisej/PubsForm.cs#L22-L65). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
public PubsForm()
{
    InitializeComponent();
}

public PubsForm(PubsDatabase db, OrmEngine engine, bool readOnly, bool smoke = false) : this()
{
    _db = db; _engine = engine; _readOnly = readOnly;
    Text = "PasseroFramework-NT | Pubs | " + engine + (readOnly ? " | Reader" : " | Editor");
    // Keep the entire fixture below the Wisej startup notification area,
    // following the already validated F17 real-browser host layout.
    if (smoke)
    {
        StartPosition = FormStartPosition.Manual;
        Location = new System.Drawing.Point(30, 145);
        Height = 700;
    }
    _window = EditSession.OpenAuthenticated(DemoPolicy.Principal(readOnly), new DemoPolicy(), a => db.Factory(engine, a));
    _publishers = new(_window, PubsQueries.Publishers, readOnly, ShowQbe, SetStatus, _publishersTab, _publishersGrid, _publishersError);
    _titles = new(_window, PubsQueries.Titles, readOnly, ShowQbe, SetStatus, _titlesTab, _titlesGrid, _titlesError);
    _sales = new(_window, PubsQueries.Sales, readOnly, ShowQbe, SetStatus, _salesTab, _salesGrid, _salesError);
    _publishers.TextField(_publishersPublisherIdBox, "Publisher ID", p => p.pub_id, (p,v) => p.pub_id = v);
    _publishers.TextField(_publishersNameBox, "Name", p => p.pub_name, (p,v) => p.pub_name = v);
    _publishers.TextField(_publishersCityBox, "City", p => p.city, (p,v) => p.city = v);
    _publishers.TextField(_publishersStateBox, "State", p => p.state, (p,v) => p.state = v);
    _publishers.TextField(_publishersCountryBox, "Country", p => p.country, (p,v) => p.country = v);
    _titles.TextField(_titlesTitleIdBox, "Title ID", p => p.title_id, (p,v) => p.title_id = v);
    _titles.TextField(_titlesTitleBox, "Title", p => p.title, (p,v) => p.title = v);
    _titles.TextField(_titlesPublisherIdBox, "Publisher ID", p => p.pub_id, (p,v) => p.pub_id = v);
    _titles.TextField(_titlesCategoryBox, "Category", p => p.type, (p,v) => p.type = v);
    _titles.NumberField(nameof(Title.price), _titlesPriceBox, "Price", p => p.price, (p,v) => p.price = v, decimal.Parse);
    _titles.NumberField(nameof(Title.ytd_sales), _titlesYtdSalesBox, "YTD sales", p => p.ytd_sales, (p,v) => p.ytd_sales = v, int.Parse);
    _sales.TextField(_salesStoreIdBox, "Store ID", p => p.stor_id, (p,v) => p.stor_id = v);
    _sales.TextField(_salesOrderBox, "Order", p => p.ord_num, (p,v) => p.ord_num = v);
    _sales.TextField(_salesTitleIdBox, "Title ID", p => p.title_id, (p,v) => p.title_id = v);
    _sales.NumberField(nameof(Sale.qty), _salesQuantityBox, "Quantity", p => p.qty, (p,v) => p.qty = v, int.Parse);
    _sales.TextField(_salesTermsBox, "Terms", p => p.payterms, (p,v) => p.payterms = v);
    _addCatalogue.Visible = !readOnly;
    ConfigureReporting();
    _titlesReport.Visible = _reportFactory is not null;
    _testActions.Visible = smoke;
    _normalStatus.Visible = !smoke;
    FormClosing += Closing;
}
```

**Expected outcome:** The same sample domain is presented in a browser host.

**Run:** `dotnet run --project samples/Passero.Framework.NT.Pubs.Wisej`; open http://127.0.0.1:5189.

### D03 — Master selection filters detail rows (desktop)

Continue D01; keep the active ViewModel and detail query synchronized with the master.

[Original source at 0.31.0, lines 65–77](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/samples/Passero.Framework.NT.Pubs.WinFormsNT/PubsForm.cs#L65-L77). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
private async void TitlesOfPublisherClick(object? sender, EventArgs e) => await RunAsync(async () =>
{
    var id = _publishers.Vm.ModelItem?.pub_id ?? throw new InvalidOperationException("Select a publisher.");
    await _titles.LoadAsync(PubsQueries.ForPublisher(id)); _tabs.SelectedIndex = 1;
    SetStatus("Titles for publisher " + id);
});

private async void SalesOfTitleClick(object? sender, EventArgs e) => await RunAsync(async () =>
{
    var id = _titles.Vm.ModelItem?.title_id ?? throw new InvalidOperationException("Select a title.");
    await _sales.LoadAsync(PubsQueries.ForTitle(id)); _tabs.SelectedIndex = 2;
    SetStatus("Sales for title " + id);
});
```

**Expected outcome:** The selected parent controls the scoped child query.

**Run:** Run D01 and select different master rows.

### D04 — Master selection filters detail rows (Wisej)

Continue D02 in a browser session; do not share an editor across users.

[Original source at 0.31.0, lines 73–85](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/samples/Passero.Framework.NT.Pubs.Wisej/PubsForm.cs#L73-L85). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
private async void TitlesOfPublisherClick(object? sender, EventArgs e) => await RunAsync(async () =>
{
    var id = _publishers.Vm.ModelItem?.pub_id ?? throw new InvalidOperationException("Select a publisher.");
    await _titles.LoadAsync(PubsQueries.ForPublisher(id)); _tabs.SelectedIndex = 1;
    SetStatus("Titles for publisher " + id);
});

private async void SalesOfTitleClick(object? sender, EventArgs e) => await RunAsync(async () =>
{
    var id = _titles.Vm.ModelItem?.title_id ?? throw new InvalidOperationException("Select a title.");
    await _sales.LoadAsync(PubsQueries.ForTitle(id)); _tabs.SelectedIndex = 2;
    SetStatus("Sales for title " + id);
});
```

**Expected outcome:** The selected parent controls the scoped child query.

**Run:** Run D02 and select different master rows.

### Hands-on acceptance matrix

| Exercise | Verify |
| --- | --- |
| Edit a store | Validation, dirty indicator, save/undo, selected row refresh |
| Choose a master and child | Master initially active; switching editors selects the corresponding ViewModel; child results are restricted |
| QBE preview and select | Fixed filters remain in effect; Cancel preserves editor; dirty target cannot be overwritten |
| Report | Dataset agrees with authorized query; real PDF opens; no surprising changes in editor |
| Reopen editor in another session | Independent state, no cross-session changes or subscriptions |
| Repeat on second backend/platform | Same business behavior, document host/platform differences rather than assuming pixel equivalence |

### Repeat the host exercise with real launch modes

- Pubs WinForms-NT: `dotnet run --project samples/Passero.Framework.NT.Pubs.WinFormsNT -- --ef`; omit `--ef` for Dapper. The `--reader` flag exercises read-only UI behavior. The `--smoke` mode uses a headless platform, not a native interactive window.
- Pubs Wisej: set `PASSERO_PUBS_ORM=EF` in the host process environment (omit for Dapper); `PASSERO_PUBS_READER=1` selects the read-only fixture. The [Wisej program](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/samples/Passero.Framework.NT.Pubs.Wisej/Program.cs) binds localhost port 5189. These demo flags are not production authentication.
- PasseroDemo WinForms-NT: `dotnet run --project samples/Passero.Framework.NT.PasseroDemo.WinFormsNT -- --hybrid`. For Wisej refer to the [Hybrid launch directions](../F21.3.1-Hybrid-ORM.md). The larger demo exercises the real model routing; compare CRUD and detail navigation, not merely the engine displayed in the title.
- Real reporting smoke: the desktop Pubs program accepts `--require-report` only when built with `EnableRdl=true`. Follow the existing reporting workflow's upstream renderer checkout/build instructions instead of treating a default smoke as report-rendering evidence.

## F22.1.10 — Result handling in both hosts

The shared [Pubs entity page](../../samples/Shared.Pubs.UI/EntityPage.cs), [PasseroDemo CRUD page](../../samples/Shared.PasseroDemo.UI/CrudPage.cs) and [master/detail page](../../samples/Shared.PasseroDemo.UI/MasterDetailPage.cs) inspect the returned VM result on load and the navigator's ExecutionResult on action completion. Both native toolbars retain their dispositions, validation and busy/dirty guards. Pubs catalog creation and Sales duplicate-order use CommitWithResultAsync in their shared services; committed handles are read only after a known commit, and cleanup warnings are reported without repeating the transaction. A successful write followed by failed UI reload must not be submitted again. RecordLookup, QBE preview/application, reporting and coordinator refresh retain their own contracts where no corresponding result API exists.
