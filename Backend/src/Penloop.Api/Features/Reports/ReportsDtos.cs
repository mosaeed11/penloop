using Penloop.Infrastructure.Services;

namespace Penloop.Api.Features.Reports;

/// <summary>The report screen: the data of both tabs and the links of the two export buttons.</summary>
public sealed record ReportResponse(ScanReport Report, string PdfUrl, string JsonUrl);

public sealed record ReportFile(byte[] Content, string ContentType, string Name);
