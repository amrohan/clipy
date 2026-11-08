using clipy.DTOs;
using Microsoft.EntityFrameworkCore;

namespace clipy.Services;

public class NoteService(
    AppDbContext db,
    IEncryptionService encryptionService,
    IFileStorageService storage) : INoteService
{
    public async Task<NoteResult> CreateNoteAsync(CreateNoteDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Content))
        {
            return new NoteResult { Success = false, ErrorMessage = "Note content is required." };
        }

        var code = string.IsNullOrWhiteSpace(dto.Code)
            ? Guid.NewGuid().ToString("n")[..6]
            : dto.Code.Trim().ToLower();

        if (await db.Notes.AnyAsync(n => n.Code == code))
        {
            return new NoteResult { Success = false, ErrorMessage = "This code is already in use. Please choose a different one." };
        }

        string? storedFileName = null;
        string? originalFileName = null;

        if (dto.File != null && dto.File.Length > 0)
        {
            originalFileName = dto.File.FileName;
            storedFileName = $"{Guid.NewGuid()}_{dto.File.FileName}";
            await storage.UploadAsync(dto.File, storedFileName);
        }

        string? hashedPassword = !string.IsNullOrWhiteSpace(dto.Password)
            ? BCrypt.Net.BCrypt.HashPassword(dto.Password)
            : null;

        var expiryDateUtc = CalculateExpiry(dto.ExpiryOption, dto.CustomExpiryDate);

        var finalContent = dto.IsEncrypted
            ? encryptionService.Encrypt(dto.Content)
            : dto.Content;

        var note = new Note
        {
            Content = finalContent,
            Code = code,
            Password = hashedPassword,
            DeleteAfterView = dto.DeleteAfterView,
            ExpiryDateUtc = expiryDateUtc,
            IsEncrypted = dto.IsEncrypted,
            FileName = storedFileName,
            OriginalFileName = originalFileName,
            UserId = dto.UserId
        };

        db.Notes.Add(note);
        await db.SaveChangesAsync();

        return new NoteResult { Success = true, Note = note };
    }

    public async Task<Note?> GetByCodeAsync(string code)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        return await db.Notes.FirstOrDefaultAsync(n => n.Code.ToLower() == code.ToLower() && n.IsActive);
    }

    public DateTime? CalculateExpiry(string expiryOption, DateTime? customExpiryDate)
    {
        return expiryOption switch
        {
            "1h" => DateTime.UtcNow.AddHours(1),
            "24h" => DateTime.UtcNow.AddDays(1),
            "7d" => DateTime.UtcNow.AddDays(7),
            "custom" when customExpiryDate.HasValue =>
                new DateTime(customExpiryDate.Value.Year, customExpiryDate.Value.Month, customExpiryDate.Value.Day, 23, 59, 59, DateTimeKind.Utc),
            _ => null
        };
    }
}

