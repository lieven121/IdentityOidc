using Identity.App.Email;

namespace Identity.App.Hosting;

public static class EmailConfig
{
    /// <summary>
    /// The sender (Email/EmailService) is registered by AutoRegisterInject as
    /// IEmailSender&lt;ApplicationUser&gt; and IAccountEmailSender; this also makes it available as
    /// itself for the admin center (test mail, previews). Its settings (the Email section,
    /// overridden in the admin center) are read through Services/SettingsService (MailSettings)
    /// for every mail.
    /// </summary>
    public static IHostApplicationBuilder ConfigureEmail(this IHostApplicationBuilder app)
    {
        app.Services.AddScoped(services => (EmailService)services.GetRequiredService<IAccountEmailSender>());
        return app;
    }
}
