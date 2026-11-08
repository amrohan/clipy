using clipy.DTOs;

namespace clipy.Services;

public interface INoteService
{
    Task<NoteResult> CreateNoteAsync(CreateNoteDto dto);
    Task<Note?> GetByCodeAsync(string code);
    DateTime? CalculateExpiry(string expiryOption, DateTime? customExpiryDate);
}

