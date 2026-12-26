namespace Penloop.Api.Features.Reports;

public sealed class ReportOptions
{
    public const string Section = "Reports";

    /// <summary>
    /// Folder for generated PDFs, relative to the app folder unless absolute. Outside wwwroot on
    /// purpose: files are only ever served through the download endpoint, which checks the org.
    /// </summary>
    public string StoragePath { get; set; } = "App_Data/reports";
}
