namespace clipy.DTOs;

public class CreateNoteDto
{
    public string Content { get; set; } = string.Empty;
    public string? Code { get; set; }
    public string? Password { get; set; }
    public bool DeleteAfterView { get; set; }
    public string ExpiryOption { get; set; } = "never";
    public DateTime? CustomExpiryDate { get; set; }
    public bool IsEncrypted { get; set; } = true;
    public string? UserId { get; set; }
    public IFormFile? File { get; set; }
}

public class NoteResult
{
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
    public Note? Note { get; set; }
}

