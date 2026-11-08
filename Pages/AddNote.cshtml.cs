using System.ComponentModel.DataAnnotations;
using clipy.DTOs;
using clipy.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace clipy.Pages;

public class AddNoteModel(
    INoteService noteService,
    UserManager<IdentityUser> userManager)
    : PageModel
{
    [BindProperty, Required(ErrorMessage = "Note content is required.")]
    public string NoteContent { get; set; } = string.Empty;

    [BindProperty] public string? Code { get; set; }

    [BindProperty] public bool DeleteAfterView { get; set; }

    [BindProperty] public string? Password { get; set; }

    [BindProperty] public string ExpiryOption { get; set; } = "never";

    [BindProperty] public DateTime? CustomExpiryDate { get; set; }

    [BindProperty] public bool IsLoading { get; set; } = false;

    [BindProperty] public IFormFile? UploadFile { get; set; }

    [BindProperty] public bool IsEncrypted { get; set; } = true;

    public string? NoteUrl { get; set; }
    public string? ErrorMessage { get; set; }

    public void OnGet()
    {
        if (TempData.ContainsKey("NoteUrl"))
        {
            NoteUrl = TempData["NoteUrl"]?.ToString();
        }
    }

    public async Task<IActionResult> OnPostAsync()
    {
        IsLoading = true;

        if (ExpiryOption == "custom" && (!CustomExpiryDate.HasValue || CustomExpiryDate.Value < DateTime.Today))
        {
            ModelState.AddModelError(nameof(CustomExpiryDate),
                "Please select a valid future date for custom expiration.");
        }

        if (!ModelState.IsValid)
        {
            IsLoading = false;
            return Page();
        }

        var result = await noteService.CreateNoteAsync(new CreateNoteDto
        {
            Content = NoteContent,
            Code = Code,
            Password = Password,
            DeleteAfterView = DeleteAfterView,
            ExpiryOption = ExpiryOption,
            CustomExpiryDate = CustomExpiryDate,
            IsEncrypted = IsEncrypted,
            UserId = userManager.GetUserId(User),
            File = UploadFile
        });

        if (!result.Success || result.Note == null)
        {
            ErrorMessage = result.ErrorMessage;
            IsLoading = false;
            return Page();
        }

        TempData["NoteUrl"] = Url.Page("/ViewNote", null, new { code = result.Note.Code }, Request.Scheme);

        return RedirectToPage();
    }
}
