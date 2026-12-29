using PersonalWeb.Data.Models;

namespace PersonalWeb.Admin.Components.Shared;

/// <summary>Passed to the field template of <see cref="ContentEditPage{T}"/>.</summary>
public sealed class ContentEditContext<T> where T : ContentModel
{
    private readonly IReadOnlyDictionary<string, string> _errors;

    public ContentEditContext(T model, IReadOnlyDictionary<string, string> errors)
    {
        Model = model;
        _errors = errors;
    }

    public T Model { get; }

    /// <summary>Validation message for a property, or null.</summary>
    public string? Error(string property) => _errors.GetValueOrDefault(property);

    public bool HasError(string property) => _errors.ContainsKey(property);
}
