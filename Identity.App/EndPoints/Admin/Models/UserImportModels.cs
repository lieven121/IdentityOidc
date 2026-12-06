using Identity.App.EndPoints.External.Models;
using Microsoft.AspNetCore.Mvc;

namespace Identity.App.EndPoints.Admin.Models;

/// <summary>The query string of users/export: the users list filter, every value optional.</summary>
public class UsersExportFilter
{
    /// <summary>Matches the email OR the username (case-insensitive, contains).</summary>
    [FromQuery]
    public string? Search { get; set; }

    /// <summary>Only members of this role (exact name).</summary>
    [FromQuery]
    public string? Role { get; set; }

    [FromQuery]
    public UserStatusFilter? Status { get; set; }

    [FromQuery]
    public UserSortField? SortBy { get; set; }

    [FromQuery]
    public bool? SortDescending { get; set; }

    public UsersFilter ToUsersFilter() => new()
    {
        Search = Search,
        Role = Role,
        Status = Status ?? UserStatusFilter.All,
        SortBy = SortBy ?? UserSortField.Email,
        SortDescending = SortDescending ?? false,
    };
}

/// <summary>One data row of an import file, with its validation and (after the import) its outcome.</summary>
public class UserImportRowDto
{
    /// <summary>The line in the file (the header is line 1).</summary>
    public int Line { get; set; }

    public string Email { get; set; } = "";
    public string Username { get; set; } = "";
    public List<string> Roles { get; set; } = [];

    /// <summary>The resolved language, or null for the default.</summary>
    public string? Language { get; set; }

    public bool SendInvite { get; set; }
    public bool EmailConfirmed { get; set; }

    /// <summary>
    /// Why the row can't be imported, as stable codes: invalid-email, invalid-username,
    /// duplicate-in-file, exists, username-exists, unknown-role, unsupported-language,
    /// invalid-value, failed. Empty when the row is valid.
    /// </summary>
    public List<string> Errors { get; set; } = [];

    /// <summary>The role names that don't exist (with unknown-role).</summary>
    public List<string> UnknownRoles { get; set; } = [];

    /// <summary>After an import: created, skipped (invalid) or failed.</summary>
    public string? Outcome { get; set; }

    /// <summary>After an import: the id of the created user.</summary>
    public string? UserId { get; set; }

    /// <summary>After an import, problems that didn't stop the user being created: role-failed, invite-failed.</summary>
    public List<string> Warnings { get; set; } = [];
}

/// <summary>users/import/preview: the validated rows; nothing is created.</summary>
public class UserImportPreviewDto
{
    public List<UserImportRowDto> Rows { get; set; } = [];
    public int Total { get; set; }
    public int Valid { get; set; }
    public int Invalid { get; set; }
}

/// <summary>users/import: the per-row report.</summary>
public class UserImportResultDto
{
    public List<UserImportRowDto> Rows { get; set; } = [];
    public int Created { get; set; }
    public int Skipped { get; set; }
    public int Failed { get; set; }
}
