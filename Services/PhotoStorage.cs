namespace KnustHallMaintenance.Services;

/// <summary>
/// Validates and stores uploaded photos under wwwroot/uploads. Used for both
/// the student's report photos and the technician's completion photos, so
/// both go through the same checks.
/// </summary>
public class PhotoStorage
{
    public const int MaxPhotoCount = 5;
    public const long MaxPhotoSize = 5 * 1024 * 1024;

    private static readonly string[] AllowedExtensions =
    {
        ".jpg",
        ".jpeg",
        ".png",
        ".webp"
    };

    private readonly IWebHostEnvironment _env;
    private readonly ILogger<PhotoStorage> _logger;

    public PhotoStorage(
        IWebHostEnvironment env,
        ILogger<PhotoStorage> logger)
    {
        _env = env;
        _logger = logger;
    }

    /// <summary>Returns one message per problem; empty when all photos are fine.</summary>
    public async Task<List<string>> ValidateAsync(
        IReadOnlyCollection<IFormFile> photos)
    {
        var errors = new List<string>();

        if (photos.Count > MaxPhotoCount)
        {
            errors.Add($"You can upload a maximum of {MaxPhotoCount} photos.");
        }

        foreach (var photo in photos)
        {
            if (photo.Length <= 0)
            {
                errors.Add("One of the selected files is empty.");
                continue;
            }

            if (photo.Length > MaxPhotoSize)
            {
                errors.Add($"{photo.FileName} is larger than 5 MB.");
                continue;
            }

            var extension =
                Path.GetExtension(photo.FileName).ToLowerInvariant();

            if (!AllowedExtensions.Contains(extension))
            {
                errors.Add($"{photo.FileName} is not a supported image type.");
                continue;
            }

            // Uploads are served publicly from wwwroot, so check the file
            // really is an image and not something renamed to .jpg.
            if (!await HasImageSignatureAsync(photo, extension))
            {
                errors.Add($"{photo.FileName} does not look like a valid image.");
            }
        }

        return errors;
    }

    /// <summary>
    /// Saves already-validated photos. If any save fails, the ones written so
    /// far are removed and the exception is rethrown.
    /// </summary>
    public async Task<List<SavedPhoto>> SaveAsync(
        IReadOnlyCollection<IFormFile> photos)
    {
        var uploadsDirectory =
            Path.Combine(_env.WebRootPath, "uploads");

        Directory.CreateDirectory(uploadsDirectory);

        var saved = new List<SavedPhoto>();

        try
        {
            foreach (var photo in photos)
            {
                var extension =
                    Path.GetExtension(photo.FileName).ToLowerInvariant();

                var fileName = $"{Guid.NewGuid():N}{extension}";
                var filePath = Path.Combine(uploadsDirectory, fileName);

                await using (var stream = new FileStream(
                                 filePath,
                                 FileMode.CreateNew,
                                 FileAccess.Write,
                                 FileShare.None))
                {
                    await photo.CopyToAsync(stream);
                }

                saved.Add(new SavedPhoto(filePath, $"/uploads/{fileName}"));
            }
        }
        catch
        {
            Delete(saved);
            throw;
        }

        return saved;
    }

    /// <summary>Best-effort removal of files whose database save failed.</summary>
    public void Delete(IEnumerable<SavedPhoto> photos)
    {
        foreach (var photo in photos)
        {
            try
            {
                if (File.Exists(photo.FilePath))
                {
                    File.Delete(photo.FilePath);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Could not delete orphaned upload {FilePath}",
                    photo.FilePath);
            }
        }
    }

    private static async Task<bool> HasImageSignatureAsync(
        IFormFile file,
        string extension)
    {
        var header = new byte[12];

        await using var stream = file.OpenReadStream();

        var read = await stream.ReadAtLeastAsync(
            header,
            header.Length,
            throwOnEndOfStream: false);

        if (read < header.Length)
        {
            return false;
        }

        return extension switch
        {
            ".jpg" or ".jpeg" =>
                header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,

            ".png" =>
                header.AsSpan(0, 8).SequenceEqual(
                    new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }),

            ".webp" =>
                header.AsSpan(0, 4).SequenceEqual("RIFF"u8) &&
                header.AsSpan(8, 4).SequenceEqual("WEBP"u8),

            _ => false
        };
    }
}

/// <param name="FilePath">Absolute path on disk.</param>
/// <param name="WebPath">Path served to browsers, e.g. /uploads/abc.jpg.</param>
public record SavedPhoto(string FilePath, string WebPath);
