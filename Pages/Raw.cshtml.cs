using clipy.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace clipy.Pages;

[IgnoreAntiforgeryToken]
public class RawModel(
    AppDbContext db,
    IEncryptionService encryptionService,
    IFileStorageService storage) : PageModel
{
    public async Task<IActionResult> OnGetAsync(string code, [FromQuery] string? p = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            return NotFound("Note code is required.\n");

        var note = await db.Notes.FirstOrDefaultAsync(n => n.Code.ToLower() == code.ToLower() && n.IsActive);

        if (note == null)
            return NotFound("Note not found.\n");

        // Expiry check
        if (note.ExpiryDateUtc.HasValue && note.ExpiryDateUtc.Value <= DateTime.UtcNow)
        {
            if (!string.IsNullOrEmpty(note.FileName))
            {
                try { await storage.DeleteAsync(note.FileName); } catch { }
            }
            db.Notes.Remove(note);
            await db.SaveChangesAsync();
            return NotFound("Note has expired.\n");
        }

        // Password check (allow ?p=password or Basic Auth)
        if (!string.IsNullOrEmpty(note.Password))
        {
            var providedPassword = p;

            if (string.IsNullOrEmpty(providedPassword) && Request.Headers.TryGetValue("Authorization", out var authHeader))
            {
                var authHeaderVal = authHeader.ToString();
                if (authHeaderVal.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        var credentialBytes = Convert.FromBase64String(authHeaderVal["Basic ".Length..].Trim());
                        var credentials = System.Text.Encoding.UTF8.GetString(credentialBytes).Split(':', 2);
                        providedPassword = credentials.Length > 1 ? credentials[1] : credentials[0];
                    }
                    catch
                    {
                        // Invalid header format
                    }
                }
            }

            if (string.IsNullOrEmpty(providedPassword) || !BCrypt.Net.BCrypt.Verify(providedPassword, note.Password))
            {
                Response.Headers["WWW-Authenticate"] = "Basic realm=\"Clipy Protected Note\"";
                return StatusCode(401, "Error: This note is password protected. Provide password via query parameter ?p=... or HTTP Basic Auth.\n");
            }
        }

        // Handle single-view delete
        if (note.DeleteAfterView)
        {
            if (!string.IsNullOrEmpty(note.FileName))
            {
                try { await storage.DeleteAsync(note.FileName); } catch { }
            }
            db.Notes.Remove(note);
            await db.SaveChangesAsync();
        }

        var content = note.IsEncrypted ? encryptionService.Decrypt(note.Content) : note.Content;

        return Content(content, "text/plain; charset=utf-8");
    }
}

