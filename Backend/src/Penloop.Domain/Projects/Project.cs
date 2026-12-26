using Penloop.Domain.Common;

namespace Penloop.Domain.Projects;

/// <summary>A website the client wants tested. Its domain lives in <see cref="ProjectDomain"/>.</summary>
public class Project : IOrgOwned
{
    public const int NameMaxLength = 200;
    public const int NotesMaxLength = 2000;

    private Project() { }

    public Guid Id { get; private set; }
    public Guid OrgId { get; private set; }
    public string Name { get; private set; } = null!;
    public string? Notes { get; private set; }
    public Guid CreatedBy { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public static Project Create(Guid orgId, string name, string? notes, Guid createdBy, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        return new Project
        {
            Id = Guid.CreateVersion7(),
            OrgId = orgId,
            Name = name.Trim(),
            Notes = Clean(notes),
            CreatedBy = createdBy,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    /// <summary>Name and notes only. Changing the domain is a separate action because it needs a new verification.</summary>
    public void UpdateDetails(string? name, string? notes, bool notesProvided, DateTimeOffset now)
    {
        if (name is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            Name = name.Trim();
        }

        if (notesProvided)
        {
            Notes = Clean(notes);
        }

        UpdatedAt = now;
    }

    public void Touch(DateTimeOffset now) => UpdatedAt = now;

    private static string? Clean(string? notes) => string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
}
