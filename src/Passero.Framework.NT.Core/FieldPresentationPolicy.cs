namespace Passero.Framework.NT;

/// <summary>Restricts presentation of an already authorized editor. Never grants data access.</summary>
public enum FieldPresentation { Hidden, ReadOnly, Editable }

public sealed record FieldPresentationContext(PasseroSessionContext? Identity, Type Model,
    string Member, DataOperation EditOperation);

public interface IFieldPresentationPolicy
{
    FieldPresentation GetPresentation(FieldPresentationContext context);
}
