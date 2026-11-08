using clipy.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace clipy.Pages;

public class DownloadModel(
    AppDbContext db,
    IFileStorageService storage
) : PageModel
{
    public async Task<IActionResult> OnGetAsync(string code, [FromQuery] string? p = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            return NotFound();

        var note = await db.Notes
            .AsNoTracking()
            .FirstOrDefaultAsync(n => n.Code.ToLower() == code.ToLower() && n.IsActive);

        if (note == null || string.IsNullOrEmpty(note.FileName))
            return NotFound();

        // Check expiration
        if (note.ExpiryDateUtc.HasValue && note.ExpiryDateUtc <= DateTime.UtcNow)
            return NotFound("This note has expired.");

        // Check password protection
        if (!string.IsNullOrEmpty(note.Password))
        {
            if (string.IsNullOrEmpty(p) || !BCrypt.Net.BCrypt.Verify(p, note.Password))
            {
                return RedirectToPage("/ViewNote", new { code });
            }
        }

        var stream = await storage.GetFileStreamAsync(note.FileName);
        return File(stream, "application/octet-stream", note.OriginalFileName ?? "download");
    }
}
