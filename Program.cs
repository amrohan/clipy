using clipy.DTOs;
using clipy.Hubs;
using clipy.Services;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorPages();
builder.Services.AddSignalR();

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection") ?? "Data Source=clipy.db"));

builder.Services.AddDefaultIdentity<IdentityUser>(options => { options.SignIn.RequireConfirmedAccount = false; })
    .AddEntityFrameworkStores<AppDbContext>();

builder.Services.AddSingleton<IEncryptionService, EncryptionService>();
builder.Services.AddScoped<INoteService, NoteService>();
builder.Services.AddSingleton<IRoomManager, RoomManager>();
builder.Services.AddSingleton<IRoomCleanupService, RoomCleanupService>();
builder.Services.AddHostedService(p =>
    (RoomCleanupService)p.GetRequiredService<IRoomCleanupService>());
builder.Services.AddHostedService<NoteCleanupService>();

var b2Bucket = builder.Configuration["B2:BucketName"];
var b2KeyId = builder.Configuration["B2:KeyId"];
if (!string.IsNullOrWhiteSpace(b2Bucket) && !string.IsNullOrWhiteSpace(b2KeyId) && !b2Bucket.Contains("your-bucket-name"))
{
    builder.Services.AddSingleton<IFileStorageService, B2StorageService>();
}
else
{
    builder.Services.AddSingleton<IFileStorageService, LocalStorageService>();
}

var app = builder.Build();

app.UseForwardedHeaders();

var publicUrlConfig = app.Configuration["PublicUrl"];
if (!app.Environment.IsDevelopment() && Uri.TryCreate(publicUrlConfig, UriKind.Absolute, out var publicUri))
{
    app.Use(async (context, next) =>
    {
        var reqHost = context.Request.Host.Host;
        var isLocal = string.IsNullOrEmpty(reqHost) ||
                      reqHost.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
                      reqHost == "127.0.0.1" ||
                      reqHost == "0.0.0.0" ||
                      reqHost == "::1";

        if (isLocal)
        {
            context.Request.Scheme = publicUri.Scheme;
            context.Request.Host = publicUri.IsDefaultPort
                ? new HostString(publicUri.Host)
                : new HostString(publicUri.Host, publicUri.Port);
        }
        else if (reqHost.Equals(publicUri.Host, StringComparison.OrdinalIgnoreCase) &&
                 publicUri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase))
        {
            context.Request.Scheme = "https";
        }

        await next();
    });
}

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

// app.UseHttpsRedirection();

app.UseStaticFiles();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapRazorPages();
app.MapHub<RoomHub>("/roomHub");

// REST API for programmatic creation (curl / scripts)
app.MapPost("/api/notes", async (
    [FromForm] string content,
    [FromForm] string? code,
    [FromForm] string? password,
    [FromForm] bool? deleteAfterView,
    [FromForm] string? expiry,
    [FromForm] bool? isEncrypted,
    IFormFile? file,
    INoteService noteService,
    HttpRequest request) =>
{
    var dto = new CreateNoteDto
    {
        Content = content,
        Code = code,
        Password = password,
        DeleteAfterView = deleteAfterView ?? false,
        ExpiryOption = string.IsNullOrWhiteSpace(expiry) ? "never" : expiry,
        IsEncrypted = isEncrypted ?? true,
        File = file
    };

    var result = await noteService.CreateNoteAsync(dto);
    if (!result.Success || result.Note == null)
    {
        return Results.BadRequest(new { error = result.ErrorMessage });
    }

    var baseUrl = $"{request.Scheme}://{request.Host}";
    return Results.Ok(new
    {
        code = result.Note.Code,
        url = $"{baseUrl}/ViewNote?code={result.Note.Code}",
        rawUrl = $"{baseUrl}/raw/{result.Note.Code}",
        expiryDateUtc = result.Note.ExpiryDateUtc
    });
}).DisableAntiforgery();

app.Run();
