# F15 — Shared UI validation (0.26.0)

Follows the F13.0 audit (A04/A05), using the existing F09/F10/F13 Core contracts.
The same shared source compiles against Wisej.NET 4.1 and WinForms-NT.
The model's existing DataAnnotations / IValidatableObject and resolved metadata
are authoritative; repositories continue their own validation and authorization.
No new validation engine, reflection, change to ORM, or alternate persistence path.

## Display and typed editor reads

```csharp
using var validation = new ValidationAdapter<Customer>(vm);
validation.BindMember(nameof(Customer.Name), message => errorProvider.SetError(nameBox, message));
validation.BindMember(nameof(Customer.Id), message => errorProvider.SetError(idBox, message));
validation.BindModel(message => modelErrorLabel.Text = message);
validation.BindSummary(message => summaryLabel.Text = message);

using var fields = new DirectBindingAdapter<Customer>(vm);
fields.BindValidated(validation, nameof(Customer.Id), c => c.Id,
    value => idBox.Text = value.ToString(),
    () => int.Parse(idBox.Text), (c, value) => c.Id = value,
    errorMessage: "Enter a whole number.");
fields.Bind(c => c.Name, value => nameBox.Text = value,
    () => nameBox.Text, (c, value) => c.Name = value, "");

using var navigator = new DataNavigator<Customer>(vm, fields.ReadControls, fields.WriteControls);
navigator.AttachValidation(validation);
```

Connect UI pending-input events to MarkEditorPending (user-originated only),
and call FlushEditors at a validation boundary or use Navigator Save/Undo.
BindValidated handles FormatException, OverflowException and InvalidCastException
with a caller-supplied safe message. All direct slot reads precede assignments;
setters must be non-throwing per F09. Do not write to the model from a display
callback. Unexpected application exceptions still propagate.
Core GetErrors(null) is still the all-errors aggregate; the additive
GetModelErrors returns only errors without a CLR member. Model errors and
conversion errors are separate, merged only for presentation. Correcting a
conversion clears that member's conversion error, not its Core validation error.
Display callbacks receive newline-separated distinct messages or an empty string.
Observer errors are isolated and available as LastObserverError.

## BindingSource and multiple contexts

```csharp
using var validation = new ValidationAdapter<Customer>(vm);
using var navigator = new DataNavigator<Customer>(vm, formBindingSource);
navigator.AttachValidation(validation);
// Explicitly connect the native binding's conversion success/failure callbacks:
validation.SetConversionError(nameof(Customer.Id), "Enter a whole number.");
// On successful conversion, clear just that conversion error:
validation.SetConversionError(nameof(Customer.Id), null);
// Flush / NotifyEdited updates DataAnnotations validation.
```

The host must push pending native control values and report conversion failures
before a command can use them (e.g. validation/binding-complete events as supported
by the host). Neither BindingSource.EndEdit nor the adapter implicitly discovers
or forces validation of every native control. Use explicit typed direct bindings
when atomic read staging is required. Native BindingSource assignment semantics
are unchanged. Errors are associated with the current buffer, never a grid row.
An attached adapter guards commands: pending invalid editor values can be retried
by Save but cannot cause persistence, navigation, or a context switch while
conversion fails. Undo discards them, and buffer replacement clears them.
The multi-VM navigator exposes AddValidatedViewModel overloads for dedicated
BindingSource or callback editors; validation and error state remain per context.
UI callbacks must execute on the owning context and must not invoke VM commands
from presentation notifications. Keep visual writable/read-only and authorization
behavior under the existing host and repository policy; UI validation is not a
security boundary.

Dispose navigators before borrowed validation adapters, then sources/VM;
the adapter detaches notifications and clears its registered displays. No resource
ownership or COM dependency is introduced. If a form replaces a control, create a
new adapter for the new form lifetime rather than retaining stale callbacks.

## Verification

The shared smoke suite covers member and object-level errors, failed staged
conversion and retry, blocked save/movement/switch, clean and dirty Undo, display
observer isolation, mixed navigator registration and borrowed ownership.
Existing solution, package, LIVE and deployment workflows remain unchanged.
Actual graphical native validation events/error provider, designers and UI AOT
are not certified. CI/LIVE pending.
