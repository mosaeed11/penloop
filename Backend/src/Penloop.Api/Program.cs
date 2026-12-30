using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi.Models;
using Penloop.Api.Common;
using Penloop.Api.Features.Account;
using Penloop.Api.Features.Auth;
using Penloop.Api.Features.Billing;
using Penloop.Api.Features.ExpertReview;
using Penloop.Api.Features.Findings;
using Penloop.Api.Features.Reports;
using Penloop.Api.Features.Scans;
using Penloop.Api.Features.Websites;
using Penloop.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddPenloopAuthentication();
builder.Services.AddPenloopRateLimits(builder.Configuration);

// One line per feature.
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<WebsitesService>();
builder.Services.AddScoped<ScansService>();
builder.Services.AddScoped<FindingsService>();
builder.Services.AddScoped<ReportsService>();
builder.Services.AddScoped<ExpertReviewService>();
builder.Services.AddScoped<ExpertDeskService>();
builder.Services.AddScoped<AccountService>();
builder.Services.AddScoped<OrganizationService>();
builder.Services.AddScoped<BillingService>();

builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(
        new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower, allowIntegerValues: false)))
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory = ValidationErrors.ToResponse;
        options.SuppressMapClientErrors = true;
    });

// React runs on another port. The refresh token is a cookie, so credentials have to be allowed.
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()));

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "PenLoop API", Version = "v1" });
    options.CustomSchemaIds(type => type.FullName?.Replace('+', '.'));
    var bearer = new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
    };
    options.AddSecurityDefinition("Bearer", bearer);
    options.AddSecurityRequirement(new OpenApiSecurityRequirement { [bearer] = [] });
});

var app = builder.Build();

app.UseMiddleware<ExceptionMiddleware>();
app.UseStatusCodePages(context => ExceptionMiddleware.WriteAsync(
    context.HttpContext,
    context.HttpContext.Response.StatusCode,
    ExceptionMiddleware.DefaultMessage(context.HttpContext.Response.StatusCode)));

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseCors();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.MapControllers();

app.Run();

public partial class Program;
