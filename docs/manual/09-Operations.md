# Performance, observability and operational troubleshooting

## Measuring the correct boundary

A data application has independent costs: database/transport latency, query plan, provider materialization, model metadata, snapshot cloning, notifications, control rendering, report processing and memory retention. Improve the bottleneck shown by measurement rather than assuming an ORM switch cures an application problem. A benchmark on an in-memory repository with generated metadata measures framework overhead, not SQL execution or UI rendering. CI allocation benchmarks have controlled baselines; deployment should measure realistic data, query concurrency, actual provider and native host.

The 0.31.0 Core preserves detached snapshots and atomic publication. Reducing unnecessary copies is valuable; exposing committed rows as writable cache references would break editing semantics. The optimization path avoids full clone/read of every row for a normal navigation, single-row update or row delta. Full public snapshots remain intentionally linear in row count. Prefer bounded snapshots, server-side criteria and realistic page sizes for interactive work; do not load an entire production table simply to let a user search it.

## Bounded snapshots and notifications

- Existing `ModelItems` and `ModelItemsShadow` remain independently cloned
  full committed snapshots; the current edit buffer is not part of those
  snapshots until commit. New `GetModelItems(offset, count)` and
  `GetModelItemsShadow(offset, count)` clone exactly the requested loaded
  range, with O(count) work and independent mutable values (including byte
  arrays). Invalid ranges fail; an empty end range is valid.
- `RowsChanged` is an opt-in committed-collection delta with kind, revision,
  current count and immutable positional indices. Reset on successful load or
  reload; Insert/Replace/Remove after committed writes; one Replace for an
  atomic changed-row batch. Navigation, local buffers, undo, failed/vetoed or
  canceled work do not publish collection deltas. Replacement indices refer
  to current positions; removal indices refer to previous positions.
  `RowsRevision` advances once per delta, even without subscribers.
  The delta follows existing state notifications. New adapters can subscribe to
  it instead of re-reading the full collection on each navigation. Existing
  PropertyChanged collection notifications are intentionally preserved for
  compatibility. No platform UI changes.
- Hot paths skip empty error-map allocations, avoid rebuilding static state
  property names, skip event-argument creation without subscribers, and reuse
  event arguments among observers. NotifyEdited emits CommandsChanged once
  after validation and state change, removing the previous duplicate; direct
  ValidateCurrent still emits it. Observer exceptions remain isolated.
- No caching of mutable POCOs or defensive snapshots; no automatic retry,
  ambiguous-commit retry, changes to query semantics, transaction boundaries
  or authorization. Scoped UoW and F13/F16 enforcement remain authoritative.

## Observability

Optional standard .NET ActivitySource and Meter both named
`Passero.Framework.NT`. No dependency on an exporter or global logging framework.
A host may subscribe using ActivityListener/MeterListener or an external
OpenTelemetry configuration. With no enabled listener, no per-operation
telemetry scope is allocated. Activities follow the ambient trace and nest
repository and persistence work within ViewModel operations.

| Instrument | Meaning |
|---|---|
| `passero.operations` | Completed operation count |
| `passero.operation.duration` | Elapsed milliseconds per operation |
| `passero.operation.rows` | Successful result/committed row count when known |

Low-cardinality metric tags: component (viewmodel/repository/persistence),
operation, outcome, ORM engine where known. Activities also carry an opaque
persistence operation GUID and optional cleanup-failure flag; IDs are never
metric dimensions. No model values, exception messages, query text, parameter
values, subject/tenant, connection strings or model type names are emitted by
the framework. ViewModel telemetry covers initiated transitions, repository
telemetry covers actual query/custom SQL execution, and persistence covers
standalone write or UoW commit including cleanup. These measurements overlap
by design: do not sum nested durations as independent time. No-op commands and
preflight failures before an operation starts are not spans. A returned
rollback outcome remains rollback even if cancellation caused it. No
instrumentation of an individual transaction entry as a second logical write.

Listener/sampler/measurement callback exceptions and discovery errors are
isolated from the actual operation and do not trigger rollback/retry or turn
a known commit into failure. Listeners execute synchronously and should not
block, mutate application state, or depend on being called exactly once in the
presence of a throwing third-party listener.

### Allocation optimizations and retained semantics

- A private current shadow references the committed row already owned by the ViewModel. The editable buffer, every public snapshot and all write inputs remain independently cloned, including byte arrays. No mutable public cache is introduced.
- Loads and SQL loads stage an exactly-sized list; only successful staging replaces the old collection. Cancellation during cloning and clone failures preserve current item, collection and revision.
- `GetModelItem(position)` returns one detached committed row without an intermediate array. Shared UI committed-row resets allocate a single list and replacement deltas clone only required rows. Binding ownership, notification order and stale revision guards are unchanged.
- .NET 10 invocation-list enumeration avoids per-publish delegate arrays while preserving individual observer isolation and order. The internal row delta takes ownership of a fresh index array and exposes a read-only wrapper. Empty error queries avoid LINQ allocation.
- No repository SQL, paging limits, authorization, edit/transaction semantics, ORM or ReportViewerCore-NT changes. Existing F20 full snapshots remain O(N).

The F20.1 measured gates compare the candidate and baseline on the same runner. The documented representative 10,000-row Move allocated 3,016 bytes on the previous path versus 2,352 on the candidate (~22% reduction); AddNew/Undo 5,792 versus 4,584 (~21%). Full snapshots were intentionally unchanged. See [F20.1 evidence and raw artifact links](../F20.1-Allocations.md) for conditions, complete measurements and structural assertions. These are allocated-byte measurements, not guaranteed improvements for process RSS, response time or database throughput.

## Monitoring and cancellation

Use the Core telemetry sources and trusted persistence callbacks to correlate operation start, completion and failures with the application session. The source catalog lists telemetry names and public contracts; wire the host's appropriate OpenTelemetry listeners/exporters. Avoid recording connection strings, SQL parameter values, personal identifiers or arbitrary raw model records. Use bounded stable dimensions instead of per-row high-cardinality labels. Measure both operation and presentation refresh; a successfully committed write can be followed by a failed UI refresh, which needs different diagnosis.

Async and CancellationToken are operation-control mechanisms, not proof of rollback. Propagate cancellation through async calls and do not block owner contexts. A request to cancel may arrive after the transaction's noncancelable commit boundary. Keep explicit outcomes, operation correlation, cleanup errors and reconciliation state in logs. Provide a clear user message when commit status is unknown; tell the user to verify rather than repeatedly pressing Save. Only retry known safe read/transient operations according to trusted provider/application policy; never add a blind write retry around CommitAsync.

## Troubleshooting guide

| Symptom | Likely contract to inspect | Appropriate corrective action |
|---|---|---|
| New displays previous row | Current editor source shared with grid, stale binding, ignored transition | Separate sources; verify buffer identity and dirty/pending command outcome |
| Save returns but grid unchanged | Veto, validation, unavailable command, observer failure or failed publication | Inspect NavigatorResult.ExecutionResult, Warning, IsCommitted and RequiresReconciliation; differentiate commit from presentation |
| Save generates duplicate records | Caller retried ambiguous commit or reused queued values | Stop writes; check authoritative result, reconcile, design explicit idempotency |
| Undo retains invalid input | Control value pending but host flush/discard path not connected | Wire MarkEditorPending and discard callbacks; don't flush on Undo |
| Wrong detail after master move | Overlapping scope loads, missing awaited synchronization | Guard dirty/busy state; await coordinator refresh and hide stale detail |
| Grid jumps or edits wrong row | Local sort or stale displayed revision | Use server-side query order and revision-tagged selection |
| Read-only user can edit in the form | UI enablement or role composition incorrect | Verify actual configured grants and disable controls; repository still must deny unauthorized write |
| Filter matches unexpected rows | Alias used instead of CLR name, wrong type/operator, database collation | Use registered field and typed values; verify actual provider semantics |
| Keyset pages overlap | Cursor/order/criteria mismatch or concurrent data changes | Reinitialize cursor with actual effective query; use appropriate consistent data strategy |
| Entity loads fail only in MySQL | Physical type or connection option mismatch | Compare fixture mapping (e.g. unsigned byte, supported SSL value) with both providers |
| Date writes fail only in PostgreSQL | Non-UTC input into timestamp with time zone | Align application date contract, mapping and fixture with provider requirements |
| Oracle query mismatches parameters | Wrong binding/alias assumptions | Use built-in parameterized provider route; test physical names and real schema |
| Non-Windows RDL text/render failure | Report host/layout switch, pinned source, fonts or unsupported native subset | Verify exact source pin and managed layout setup before report creation, reproduce minimal template |
| WASM full AOT fails on System.Drawing.Managed.dll.bc | Known LLVM 19.1.0 problem, separate from Core tests | Track deferred issue; do not treat excluded full browser case as passed |
| Form close raises binding exception | Native controls still attached to reset source | Detach bindings/grids before disposing/resetting adapters; await active work |

## Debugging sequence

First establish the exact Git/package version, provider, ORM route, target runtime and user scope. Reproduce against a fresh disposable database when possible. Use the compiled walkthrough to isolate repository/editor behavior from control events; use the demo runtime smoke to isolate UI binding and lifecycle. Check actual schema, constraints and physical mapped types before changing Core metadata. Reproduce with the other engine only when comparing common contracts; it is not an excuse to bypass a failing authorization or transaction rule.

For a query problem, log a safe normalized description of criteria/operators and selected model/route, verify CLR names against the metadata, and reproduce with controlled values. For write failures, capture actual outcome, original key/token semantics, validation phase, authorization and transaction completion as appropriate. For UI failures, establish whether a command was dispatched, editor input converted, dirty guard applied, and committed result published; inspect the revision of the displayed row list. For a report failure, separate dataset production from format generation and host delivery before modifying the renderer.

Use the actual Actions matrices for compatibility evidence. An excluded or skipped test is not a passing test, and a successful compilation does not certify native graphical behavior or full AOT. The deployment chapter details exact baseline compatibility. Record the environment, the checked-out SHA, the workflow and job links, expected behavior, actual failure, minimal reproduction and resulting verification. Keep fixture/test data isolated and free of production credentials.

## Extending test coverage for a real deployment

Create an application-specific provider fixture for representative tables, including generated values and concurrency. Test both initial load and incremental edits, failed query staging, role boundaries, stale revision, failed validation, commit ambiguity and dependent transaction rollback. Include headless and actual native interactive checks where available. For reporting, use known multi-page datasets and compare substantive output including format and layout across intended OS targets. For deployment, test exact RID, .NET SDK, trimming mode, AOT and the real host, distinguishing Core tests from actual ORM and UI execution. Maintain at least one test of a clean external NuGet-only consumer to catch accidental project-reference coupling.

## Release discipline

Keep source, documentation and export artifacts on the same immutable revision. The manual's generated declarations come from the checked-out source and preserve links to that revision. The architectural and usage chapters explain the intended contracts; the catalog adds actual declared signatures. Public overloads, supported DBMS behaviors and deployment limitations should be updated when implementation changes, while historical phase documents retain their test records. Do not silently advance the baseline version as part of a documentation-only change.

## F22.1.9 — Device, migration and deployment workbook

### O01 — GS1, AIM and Digital Link

This self-contained body uses the portable Passero.Framework.NT.Barcode namespace (see using directives in the full program). It includes plain Unicode and invalid data, not only happy paths.

[Original source at 0.31.0, lines 6–28](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/tests/Passero.Framework.NT.Barcode.Tests/Program.cs#L6-L28). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

const string gtin = "09506000134352";
var raw = "]C101" + gtin + "1727010110LOT123\u001d21SERIAL";
var scan = BarcodeInterpreter.Decode(raw);
Check(scan.RawValue == raw && scan.AimPrefix == "]C1" && scan.Gs1Error is null,"AIM / GS1");
Check(scan.GetAiValue("01") == gtin && scan.GetAiValue("17") == "270101" &&
      scan.GetAiValue("10") == "LOT123" && scan.GetAiValue("21") == "SERIAL","AI extraction");
Check(BarcodeInterpreter.Decode("(01)" + gtin + "(10)LOT(21)SN").GetAiValue("21")=="SN","HRI");
Check(BarcodeInterpreter.Decode("https://example.test/01/"+gtin+"/10/A%2FB?17=270101").GetAiValue("10")=="A/B","Digital Link");
Check(BarcodeInterpreter.Decode("https://example.test/products/123").ApplicationIdentifiers.Count==0,"ordinary URL");
Check(BarcodeInterpreter.Decode("café").Value=="café","ordinary Unicode");
Check(BarcodeInterpreter.Decode("]C101"+gtin+"10Aé21B",legacySeparators:true).GetAiValue("21")=="B","legacy separator");
Check(BarcodeInterpreter.Decode("]C101123").Gs1Error is not null,"truncated");
Check(BarcodeInterpreter.Decode("(01)09506000134351").Gs1Error is not null,"check digit");
Check(BarcodeInterpreter.Decode("(10)A(10)B").Gs1Error is not null,"duplicate");
Check(BarcodeInterpreter.Decode("(99)A").Gs1Error is not null,"unknown AI");
Check(BarcodeInterpreter.Decode("(3103)000125").GetAiValue("3103")=="000125","decimal AI");
Check(BarcodeInterpreter.Decode("]C110A\u001d").Gs1Error is not null,"trailing separator");
Check(BarcodeInterpreter.Decode("]C110A21B").GetAiValue("10")=="A21B","never guess missing separators");
```

**Expected outcome:** GS1 application identifiers are extracted, malformed input is detected, ordinary URLs are not misclassified, and missing separators are not guessed.

**Run:** `dotnet run --project tests/Passero.Framework.NT.Barcode.Tests -c Release`.

### O02 — Keyboard text and image acquisition

Use the desktop barcode fixture and ZXing-generated pixel buffers. The wedge path submits text, not a COM-port connection. A camera is not required for this synthetic test.

[Original source at 0.31.0, lines 30–61](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/tests/Passero.Framework.NT.Barcode.Tests/Program.cs#L30-L61). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
using var reader = new Reader();
int events = 0;
reader.ScanSuccess += (_, _) => events++;
foreach (var (format, value) in new[] {(BarcodeFormat.QR_CODE,"Passero QR"),
    (BarcodeFormat.CODE_128,"PRODUCT-123"),(BarcodeFormat.DATA_MATRIX,"Passero DM")})
{
    var matrix = new MultiFormatWriter().encode(value,format,320,format == BarcodeFormat.DATA_MATRIX ? 320 : 160);
    const int quiet = 16;
    int width = matrix.Width + 2*quiet, height = matrix.Height + 2*quiet;
    var pixels = Enumerable.Repeat((byte)255,width*height).ToArray();
    for (int y=0;y<matrix.Height;y++)
        for(int x=0;x<matrix.Width;x++)
            pixels[(y+quiet)*width+x+quiet]=matrix[x,y] ? (byte)0 : (byte)255;
    var result = reader.ScanFrame(new(width,height,pixels));
    Check(result?.Value==value && result.Symbology==format.ToString(),$"decode {format}");
}
Check(events==3,"three events");
Check(reader.ScanFrame(new(32,32,Enumerable.Repeat((byte)255,1024).ToArray())) is null,"blank");
Check(events==3,"blank publishes no success");
try { reader.ScanFrame(new(10,10,new byte[99])); throw new Exception("Accepted invalid buffer"); }
catch (ArgumentException) { }
try { reader.ScanFrame(new(int.MaxValue,2,[])); throw new Exception("Accepted oversized frame"); }
catch (ArgumentException) { }
using var cancellation = new CancellationTokenSource();
cancellation.Cancel();
try { await reader.CaptureAsync(new EmptySource(),cancellation.Token); throw new Exception("Cancellation ignored"); }
catch (OperationCanceledException) { }
Check(await reader.CaptureAsync(new EmptySource()) is null,"no frame");
Check(reader.SubmitText("ABC").Value=="ABC" && events==4,"keyboard/serial text");
reader.Dispose();
try { reader.SubmitText("ABC"); throw new Exception("Accepted after dispose"); }
catch (ObjectDisposedException) { }
```

**Expected outcome:** QR, Code 128 and Data Matrix decode; invalid buffers and canceled capture do not publish a successful scan; submitted text is processed separately.

**Run:** `dotnet run --project tests/Passero.Framework.NT.Barcode.Tests -c Release`.

### O03 — Serial framing preserves GS and recovers after overflow

Run the barcode regression; CR/LF delimit scan frames and GS is data inside a frame. Do not strip the group separator when passing barcode strings.

[Original source at 0.31.0, lines 63–80](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/tests/Passero.Framework.NT.Barcode.Tests/Program.cs#L63-L80). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
var framer = new SerialFrameBuffer();
var frames = new List<byte[]>();
int overflows = 0;
framer.Append(new byte[] {65,29,66,13},frames.Add,()=>overflows++);
framer.Append(new byte[] {10,67,13,68},frames.Add,()=>overflows++);
framer.Flush(frames.Add);
Check(frames.Count == 3 && frames[0].SequenceEqual(new byte[] {65,29,66}) &&
    frames[1].SequenceEqual(new byte[] {67}) && frames[2].SequenceEqual(new byte[] {68}),"serial CRLF and GS");
framer.Append(new byte[SerialFrameDecoder.MaximumBytes+1],frames.Add,()=>overflows++);
framer.Append(new byte[] {13,69,10},frames.Add,()=>overflows++);
Check(overflows == 1 && frames.Count == 4 && frames[3].SequenceEqual(new byte[] {69}),"serial overflow recovery");
var base64 = Convert.ToBase64String(System.Text.Encoding.Latin1.GetBytes("]C110A\u001d21B"));
Check(SerialFrameDecoder.DecodeBase64(base64).GetAiValue("21")=="B","lossless GS transport");
Check(SerialFrameDecoder.DecodeBase64(Convert.ToBase64String(new byte[]{233})).Value=="é","Latin1 preserved");
Console.WriteLine("PASS F21.4.8.1 barcode reader / GS1 / serial framing");

await SerialRadTests.RunAsync().WaitAsync(TimeSpan.FromSeconds(30));
Console.WriteLine("PASS F21.4.8.8 serial component metadata / lifecycle / exclusive ports");
```

**Expected outcome:** The fixture checks CRLF handling, overflow recovery and lossless Latin-1/base64 transport, then invokes the RAD serial tests.

**Run:** `dotnet run --project tests/Passero.Framework.NT.Barcode.Tests -c Release`.

### O04 — Desktop serial component metadata

Use the actual component and test design site. Configure PortName in the PropertyGrid; its dropdown is non-exclusive so a valid manually typed path can be used.

[Original source at 0.31.0, lines 21–43](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/tests/Passero.Framework.NT.Barcode.Tests/SerialRadTests.cs#L21-L43). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
public static async Task RunAsync()
{
    using var container = new Container();
    using var component = new SerialBarcodeReader(container);
    Check(container.Components[0] == component && !component.IsConnected, "container registration");
    var props = TypeDescriptor.GetProperties(component);
    Check(props[nameof(component.PortName)]!.Converter.GetStandardValuesSupported() &&
        !props[nameof(component.PortName)]!.Converter.GetStandardValuesExclusive(), "port dropdown");
    Check(TypeDescriptor.GetDefaultProperty(component)?.Name == nameof(component.PortName) &&
        TypeDescriptor.GetDefaultEvent(component)?.Name == nameof(component.OnBarcodeScanned), "designer defaults");
    Check(props[nameof(component.IsConnected)]!.IsReadOnly &&
        props[nameof(component.IsConnected)]!.SerializationVisibility == DesignerSerializationVisibility.Hidden,
        "runtime state not serialized");
    Check(component.PortName == "" && component.BaudRate == 9600 && component.DataBits == 8 &&
        component.Parity == Parity.None && component.StopBits == StopBits.One &&
        component.Handshake == Handshake.None && component.IdleMilliseconds == 300, "RAD defaults");

    string port = OperatingSystem.IsWindows() ? "COM999" : "/dev/passero-fake-999";
    string anotherPort = OperatingSystem.IsWindows() ? "COM998" : "/dev/passero-fake-998";
    using var design = new SerialBarcodeReader(_ => throw new Exception("Designer opened a device"));
    design.Site = new DesignSite(design);
    design.PortName = port;
    await Throws<InvalidOperationException>(() => design.ConnectAsync());
```

**Expected outcome:** PortName and OnBarcodeScanned are designer defaults, IsConnected is not serialized, and the designer must never open a port.

**Run:** `dotnet run --project tests/Passero.Framework.NT.Barcode.Tests -c Release`.

### O05 — Desktop serial connect, exclusive leases and reconnect

The fixture injects fake adapters to make event ordering deterministic. On real hardware use the public component, actual PortName and device settings; do not copy the fake port factory.

[Original source at 0.31.0, lines 44–84](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/tests/Passero.Framework.NT.Barcode.Tests/SerialRadTests.cs#L44-L84). Source excerpt; run the enclosing project with its existing models, helpers and setup.

```csharp
var firstPort = new FakePort();
SerialScanOptions? captured = null;
using var first = new SerialBarcodeReader(o => { captured = o; return firstPort; })
{
    PortName = port, BaudRate = 19200, DataBits = 7, Parity = Parity.Even,
    StopBits = StopBits.Two, Handshake = Handshake.XOnXOff, IdleMilliseconds = 0,
    Utf8 = true, AssumeGs1 = true
};
var events = new ConcurrentQueue<string>();
var scanned = new TaskCompletionSource<BarcodeScan>(TaskCreationOptions.RunContinuationsAsynchronously);
first.OnConnect += (_, _) => events.Enqueue("connect");
first.OnBarcodeScanned += (_, e) => { events.Enqueue("scan"); scanned.TrySetResult(e.Scan); };
first.OnDisconnect += (_, _) => events.Enqueue("disconnect");
await first.Connect();
Check(first.IsConnected && captured == new SerialScanOptions(port, 19200, Parity.Even,
    7, StopBits.Two, Handshake.XOnXOff, 0, true, true), "configuration snapshot");
var result = await scanned.Task.WaitAsync(TimeSpan.FromSeconds(5));
Check(result.Value == "(10)LOT" && result.GetAiValue("10") == "LOT", "scan delivered");

int secondOpens = 0;
var secondPort = new FakePort();
using var second = new SerialBarcodeReader(_ => { secondOpens++; return secondPort; })
{ PortName = OperatingSystem.IsWindows() ? port.ToLowerInvariant() : port };
int contentionErrors = 0;
second.ScanError += (_, _) => contentionErrors++;
await Throws<InvalidOperationException>(() => second.ConnectAsync());
Check(secondOpens == 0 && contentionErrors == 1 && second.LastError is InvalidOperationException,
    "exclusive port before opening");
await Throws<InvalidOperationException>(() => first.ConnectAsync());

var otherPort = new FakePort();
using var other = new SerialBarcodeReader(_ => otherPort) { PortName = anotherPort };
await other.ConnectAsync();
Check(other.IsConnected && first.IsConnected, "distinct ports concurrent");
await first.Disconnect();
Check(!first.IsConnected && firstPort.Closed && events.SequenceEqual(new[]{"connect","scan","disconnect"}),
    "event order and release");
await second.ConnectAsync();
Check(second.IsConnected && secondOpens == 1, "released port reusable");
await second.DisconnectAsync();
await other.DisconnectAsync();
```

**Expected outcome:** One owner per port, distinct ports may run together, successful disconnect releases the lease, and another instance may connect afterwards.

**Run:** `dotnet run --project tests/Passero.Framework.NT.Barcode.Tests -c Release`.

### Choose barcode transport deliberately

USB keyboard wedge is keyboard input: focus, prefix/suffix and duplicate scan handling belong to the host/application; it does not require opening a serial port. A USB virtual COM or physical serial scanner requires explicit port and framing configuration. Desktop use OS device enumeration and permissions; Wisej uses client Web Serial, not a server COM name. A browser requires a supported secure context, user interaction and permission, plus appropriate cleanup on disconnect/session disposal. Do not bypass these constraints or interpret simulated tests as real hardware acceptance. Read the [barcode phase](../F21.4.8.1-Barcode-Reader.md), [desktop RAD phase](../F21.4.8.8-SerialBarcodeReader-Desktop-RAD.md) and the [pinned Wisej component](https://github.com/gdelgiovine/PasseroFramework-NT/blob/be945716737207e5ef08a87598eb24f0a9054fcd/src/Passero.Framework.NT.Barcode.Wisej/SerialBarcodeReader.cs). Test the browser serial core using `node --test tests/serial/serial-core.test.cjs`.

### Migration and deployment exercise

| Step | Checkpoint |
| --- | --- |
| Inventory DEV form and business behavior | Keep a list of model mappings, custom SQL, ViewModel state, event order, controls, reports and authorization; do not change DEV |
| Select packages | Use only the appropriate 0.31.0 consolidated distribution; do not mix legacy split packages with consolidated assemblies |
| Migrate model and repository | Validate key, timestamp, computed members, provider dialect and transaction boundaries against fixtures |
| Migrate code-behind and designer | Keep partial files paired, initialize only static controls in the designer, attach the current session at runtime |
| Verify authorization and devices | Test tenant separation, external host claims and actual device consent/ownership in the target environment |
| Package and deploy | Use a clean NuGet-only consumer, real OS/RID and host; protect connection strings and secrets; test backups and rollback rehearsals |
| Acceptance | Record exact SHA, CI evidence and manual visual/design-time, external IdP, hardware and workload acceptance |

The [deployment audit](../F21.2-Deployment.md) documents trimmed and Native AOT Core consumers, interpreted WinForms-NT browser and the excluded full browser AOT case. Do not mark the latter as passing or infer full ORM/UI AOT from Core. The [final validation report](../F21.4.9-Final-Validation.md) is the authoritative historical gate; F22.1 is documentation consolidation only. It does not publish packages or authorize an RC release.
