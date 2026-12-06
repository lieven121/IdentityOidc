using System.Net.Mail;
using System.Text;
using Identity.App.Data;
using Identity.App.Email;
using Identity.App.EndPoints.Admin.Models;
using Identity.App.EndPoints.External.Models;
using Identity.App.Helpers;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Identity.App.Services;

/// <summary>
/// CSV export and import of users (admin center). An import file has a header row with at least
/// an email column; username, roles (separated by ; | or ,), language, send_invite and
/// email_confirmed are optional, other columns (such as those of an export) are ignored.
/// </summary>
[RegisterScoped]
public class UserImportExportService(
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole> roleManager,
    ApplicationDbContext dbContext,
    UserManagementService userManagement,
    ServerTranslations translations,
    AccountMailer mailer,
    SecurityAudit audit,
    ILogger<UserImportExportService> logger)
{
    public const int MaxExportRows = 100_000;
    public const int MaxImportRows = 5000;

    /// <summary>The largest import file accepted (2 MB: 5000 rows of a few hundred bytes).</summary>
    public const long MaxImportBytes = 2 * 1024 * 1024;

    private static readonly char[] RoleSeparators = [';', '|', ','];

    // Header names (lowercase, without spaces, _ and -) -> column.
    private static readonly Dictionary<string, string> Columns = new(StringComparer.Ordinal)
    {
        ["email"] = "email",
        ["emailaddress"] = "email",
        ["mail"] = "email",
        ["username"] = "username",
        ["user"] = "username",
        ["roles"] = "roles",
        ["role"] = "roles",
        ["language"] = "language",
        ["lang"] = "language",
        ["sendinvite"] = "sendInvite",
        ["invite"] = "sendInvite",
        ["emailconfirmed"] = "emailConfirmed",
        ["confirmed"] = "emailConfirmed",
    };

    /// <summary>The users matching the filter as CSV: id, email, username, roles, status, 2FA, email confirmed, language.</summary>
    public async Task<byte[]> ExportCsvAsync(UsersFilter filter, CancellationToken cancellationToken = default)
    {
        var query = await userManagement.FilterAsync(filter);
        var users = await UserManagementService.OrderUsers(query, filter.SortBy, filter.SortDescending)
            .Take(MaxExportRows)
            .ToListAsync(cancellationToken);

        var ids = query.Select(u => u.Id);
        var roles = (await dbContext.UserRoles
                .Where(ur => ids.Contains(ur.UserId))
                .Join(dbContext.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => new { ur.UserId, r.Name })
                .ToListAsync(cancellationToken))
            .Where(x => x.Name != null)
            .ToLookup(x => x.UserId, x => x.Name!);

        var now = DateTimeOffset.UtcNow;
        var csv = new Csv("id", "email", "username", "roles", "status", "two_factor", "email_confirmed", "language");
        foreach (var u in users)
        {
            var status = u.DeactivatedAt != null ? "deactivated" : u.LockoutEnd > now ? "locked" : "active";
            csv.Row(u.Id, u.Email, u.UserName, string.Join(';', roles[u.Id].Order(StringComparer.OrdinalIgnoreCase)),
                status, u.TwoFactorEnabled, u.EmailConfirmed, u.Language);
        }

        audit.Log(SecurityEvent.UsersExported, detail: $"{users.Count} user(s)");
        return csv.ToBytes();
    }

    /// <summary>Parses and validates an import file. Throws <see cref="UserImportException"/> for a file that can't be used.</summary>
    public async Task<UserImportPreviewDto> PreviewAsync(IFormFile file, bool defaultSendInvite, CancellationToken cancellationToken = default)
    {
        var rows = await ValidateAsync(await ReadAsync(file, cancellationToken), defaultSendInvite, cancellationToken);
        var valid = rows.Count(r => r.Errors.Count == 0);
        return new UserImportPreviewDto { Rows = rows, Total = rows.Count, Valid = valid, Invalid = rows.Count - valid };
    }

    /// <summary>
    /// Creates the users of the valid rows (invalid rows are skipped), adds their roles and sends
    /// the invites that were asked for. Throws <see cref="UserImportException"/> for a file that can't be used.
    /// </summary>
    public async Task<UserImportResultDto> ImportAsync(IFormFile file, bool defaultSendInvite, CancellationToken cancellationToken = default)
    {
        var rows = await ValidateAsync(await ReadAsync(file, cancellationToken), defaultSendInvite, cancellationToken);
        var result = new UserImportResultDto { Rows = rows };

        foreach (var row in rows)
        {
            if (row.Errors.Count > 0)
            {
                row.Outcome = "skipped";
                result.Skipped++;
                continue;
            }

            var user = new ApplicationUser
            {
                Email = row.Email,
                UserName = row.Username,
                // An invited user confirms the address by accepting the invite.
                EmailConfirmed = row.EmailConfirmed && !row.SendInvite,
                Language = row.Language,
            };
            var created = await userManager.CreateAsync(user);
            if (!created.Succeeded)
            {
                logger.LogWarning("Import line {Line}: user {Email} not created: {Errors}", row.Line, row.Email,
                    string.Join(", ", created.Errors.Select(e => e.Code)));
                audit.Log(SecurityEvent.UserCreated, success: false, userEmail: row.Email,
                    detail: $"import: {string.Join(", ", created.Errors.Select(e => e.Code))}");
                row.Errors.Add("failed");
                row.Outcome = "failed";
                result.Failed++;
                continue;
            }

            audit.Log(SecurityEvent.UserCreated, userId: user.Id, userEmail: user.Email, detail: $"email '{user.Email}' (import)");
            row.UserId = user.Id;
            row.Outcome = "created";
            result.Created++;

            // The same guards as the admin UI (ChangeRoleMembershipAsync).
            foreach (var role in row.Roles)
            {
                if (await userManagement.AddUserToRoleByIdAsync(user.Id, role) != RoleMembershipResult.Ok &&
                    !row.Warnings.Contains("role-failed"))
                    row.Warnings.Add("role-failed");
            }

            if (row.SendInvite && !await mailer.SendInviteAsync(user))
                row.Warnings.Add("invite-failed");
        }

        audit.Log(SecurityEvent.UsersImported, success: result.Failed == 0,
            detail: $"created {result.Created}, skipped {result.Skipped}, failed {result.Failed}");
        return result;
    }

    private static async Task<List<string[]>> ReadAsync(IFormFile? file, CancellationToken cancellationToken)
    {
        if (file == null || file.Length == 0)
            throw new UserImportException("import.empty");
        if (file.Length > MaxImportBytes)
            throw new UserImportException("import.too-large", MaxImportBytes / 1024 / 1024);

        string text;
        using (var reader = new StreamReader(file.OpenReadStream(), Encoding.UTF8, detectEncodingFromByteOrderMarks: true))
            text = await reader.ReadToEndAsync(cancellationToken);

        try
        {
            var rows = Csv.Parse(text)
                .Where(r => r.Any(c => !string.IsNullOrWhiteSpace(c)))
                .ToList();
            if (rows.Count < 2)
                throw new UserImportException("import.empty");
            if (rows.Count - 1 > MaxImportRows)
                throw new UserImportException("import.too-many-rows", MaxImportRows);
            return rows;
        }
        catch (FormatException)
        {
            throw new UserImportException("import.invalid-file");
        }
    }

    private async Task<List<UserImportRowDto>> ValidateAsync(List<string[]> table, bool defaultSendInvite, CancellationToken cancellationToken)
    {
        // Header: column name -> index.
        var header = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < table[0].Length; i++)
        {
            var name = new string(table[0][i].Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
            if (Columns.TryGetValue(name, out var column))
                header.TryAdd(column, i);
        }
        if (!header.ContainsKey("email"))
            throw new UserImportException("import.no-email-column");

        string Cell(string[] row, string column)
            => header.TryGetValue(column, out var index) && index < row.Length ? row[index].Trim() : "";

        var existingRoles = (await roleManager.Roles.Select(r => r.Name).ToListAsync(cancellationToken))
            .Where(n => n != null)
            .ToDictionary(n => n!, n => n!, StringComparer.OrdinalIgnoreCase);
        var allowedNameCharacters = userManager.Options.User.AllowedUserNameCharacters;

        var rows = new List<UserImportRowDto>();
        var emailsInFile = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var namesInFile = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // Line numbers: blank lines were dropped, so this is the data row number + 1 (header).
        var line = 1;
        foreach (var cells in table.Skip(1))
        {
            line++;
            var row = new UserImportRowDto { Line = line, Email = Cell(cells, "email") };
            var username = Cell(cells, "username");
            row.Username = username.Length > 0 ? username : row.Email;

            var validEmail = IsValidEmail(row.Email);
            if (!validEmail)
                row.Errors.Add("invalid-email");
            // A username taken from an invalid email is reported as the email only.
            if ((username.Length > 0 || validEmail) && row.Username.Length > 256 ||
                (!string.IsNullOrEmpty(allowedNameCharacters) && row.Username.Any(c => !allowedNameCharacters.Contains(c))))
                row.Errors.Add("invalid-username");
            if ((row.Email.Length > 0 && !emailsInFile.Add(row.Email)) || !namesInFile.Add(row.Username))
                row.Errors.Add("duplicate-in-file");

            foreach (var role in Cell(cells, "roles").Split(RoleSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (existingRoles.TryGetValue(role, out var roleName))
                {
                    if (!row.Roles.Contains(roleName))
                        row.Roles.Add(roleName);
                }
                else if (!row.UnknownRoles.Contains(role, StringComparer.OrdinalIgnoreCase))
                {
                    row.UnknownRoles.Add(role);
                }
            }
            if (row.UnknownRoles.Count > 0)
                row.Errors.Add("unknown-role");

            if (Cell(cells, "language") is { Length: > 0 } language)
            {
                row.Language = translations.ResolveLanguage(language);
                if (row.Language == null)
                    row.Errors.Add("unsupported-language");
            }

            var sendInvite = ParseBool(Cell(cells, "sendInvite"), defaultSendInvite);
            var emailConfirmed = ParseBool(Cell(cells, "emailConfirmed"), false);
            if (sendInvite == null || emailConfirmed == null)
                row.Errors.Add("invalid-value");
            row.SendInvite = sendInvite ?? false;
            row.EmailConfirmed = emailConfirmed ?? false;

            rows.Add(row);
        }

        // Duplicates in the database, in a few queries.
        var emails = rows.Where(r => r.Email.Length > 0).Select(r => userManager.NormalizeEmail(r.Email)).Distinct().ToList();
        var names = rows.Select(r => userManager.NormalizeName(r.Username)).Distinct().ToList();
        var takenEmails = new HashSet<string>(StringComparer.Ordinal);
        var takenNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var chunk in emails.Chunk(500))
            takenEmails.UnionWith(await dbContext.Users.Where(u => u.NormalizedEmail != null && chunk.Contains(u.NormalizedEmail))
                .Select(u => u.NormalizedEmail!).ToListAsync(cancellationToken));
        foreach (var chunk in names.Chunk(500))
            takenNames.UnionWith(await dbContext.Users.Where(u => u.NormalizedUserName != null && chunk.Contains(u.NormalizedUserName))
                .Select(u => u.NormalizedUserName!).ToListAsync(cancellationToken));

        foreach (var row in rows)
        {
            if (row.Email.Length > 0 && takenEmails.Contains(userManager.NormalizeEmail(row.Email)))
                row.Errors.Add("exists");
            else if (takenNames.Contains(userManager.NormalizeName(row.Username)))
                row.Errors.Add("username-exists");
        }

        return rows;
    }

    private static bool IsValidEmail(string email)
        => email.Length is > 0 and <= 256
           && !email.Any(char.IsWhiteSpace)
           && MailAddress.TryCreate(email, out var address)
           && string.Equals(address.Address, email, StringComparison.Ordinal)
           && address.Host.Contains('.');

    /// <summary>Empty: the default. Null: not a yes/no value.</summary>
    private static bool? ParseBool(string value, bool @default) => value.ToLowerInvariant() switch
    {
        "" => @default,
        "true" or "yes" or "y" or "1" or "ja" or "j" or "oui" or "o" or "x" => true,
        "false" or "no" or "n" or "0" or "nee" or "non" => false,
        _ => null,
    };
}

/// <summary>An import file that can't be used; the code is a key in the server messages namespace.</summary>
public class UserImportException(string code, params object?[] args) : Exception(code)
{
    public string Code { get; } = code;
    public object?[] Args { get; } = args;
}
