using Identity.App.Services;
using Microsoft.AspNetCore.Components;

namespace Identity.App.Email.EmailTemplates;

/// <summary>Base of the mail templates: the model plus the translated texts of the mail namespace.</summary>
public abstract class EmailTemplateBase : ComponentBase
{
    [Parameter, EditorRequired]
    public EmailModel Model { get; set; } = null!;

    [Inject]
    public ServerTranslations Translations { get; set; } = null!;

    /// <summary>A text of the mail namespace in the mail's language.</summary>
    protected string T(string key, params object?[] args) => Translations.Get("mail", key, Model.Culture, args);

    /// <summary>A text of this mail kind, e.g. K("intro") for "invite.intro".</summary>
    protected string K(string key, params object?[] args) => T($"{Model.Kind}.{key}", args);
}
