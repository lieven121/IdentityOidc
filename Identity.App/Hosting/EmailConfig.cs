using Identity.App.Email;

namespace Identity.App.Hosting;

public static class EmailConfig
{
    /// <summary>
    /// Binds the Email section. The sender itself (Email/EmailService, registered as
    /// IEmailSender&lt;ApplicationUser&gt; and IAccountEmailSender) is registered by AutoRegisterInject.
    /// </summary>
    public static IHostApplicationBuilder ConfigureEmail(this IHostApplicationBuilder app)
    {
        var section = app.Configuration.GetSection(EmailSettings.SectionName);
        app.Services.Configure<EmailSettings>(section);
        app.Services.Configure<InviteTokenProviderOptions>(options =>
        {
            var days = section.GetValue<int?>(nameof(EmailSettings.InviteLifetimeDays)) ?? 7;
            options.TokenLifespan = TimeSpan.FromDays(Math.Max(days, 1));
        });
        return app;
    }
}
