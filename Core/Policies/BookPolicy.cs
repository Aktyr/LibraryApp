namespace LibApp.Core.Policies;

public static class BookPolicy
{
    public const int MaxTitleLength = 100;
    public const int MaxAuthorLength = 100;
    public const int MaxGenreLength = 100;
    public const int MaxPublisherLength = 100;
    public const int MaxDescriptionLength = 2000;
    public const int MaxImageUrlLength = 500;
    public const int MaxFutureYearOffset = 5;

    public static int MaxYear => DateTime.UtcNow.Year + MaxFutureYearOffset;

    /// <summary>
    /// Проверяет параметры книги. Description и CoverUrl необязательны:
    /// пустая строка допустима и означает «не задано». CoverUrl, если задан,
    /// должен быть абсолютным http/https-адресом.
    /// </summary>
    public static List<PolicyError> Validate(
        string? title,
        string? author,
        int year,
        string? publisher,
        string? genre,
        string? description = null,
        IReadOnlyCollection<string>? imageUrls = null)
    {
        var errors = new List<PolicyError>();

        if (string.IsNullOrWhiteSpace(title))
            errors.Add(new(PolicyErrorCode.BookTitleRequired));
        else if (title.Length > MaxTitleLength)
            errors.Add(new PolicyError(PolicyErrorCode.BookTitleTooLong, MaxTitleLength));

        if (string.IsNullOrWhiteSpace(author))
            errors.Add(new(PolicyErrorCode.BookAuthorRequired));
        else if (author.Length > MaxAuthorLength)
            errors.Add(new PolicyError(PolicyErrorCode.BookAuthorTooLong, MaxAuthorLength));

        if (year < 0 || year > MaxYear)
            errors.Add(new PolicyError(PolicyErrorCode.BookYearOutOfRange, MaxYear));

        if (string.IsNullOrWhiteSpace(publisher))
            errors.Add(new PolicyError(PolicyErrorCode.BookPublisherRequired));

        if (genre?.Length > MaxGenreLength)
            errors.Add(new PolicyError(PolicyErrorCode.BookGenreTooLong, MaxGenreLength));

        if (description?.Length > MaxDescriptionLength)
            errors.Add(new PolicyError(PolicyErrorCode.BookDescriptionTooLong, MaxDescriptionLength));

        if (imageUrls is not null)
        {
            foreach (var url in imageUrls)
            {
                if (string.IsNullOrWhiteSpace(url)) continue;
                if (url.Length > MaxImageUrlLength)
                    errors.Add(new PolicyError(PolicyErrorCode.BookImageUrlTooLong, MaxImageUrlLength));
                else if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
                         (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                    errors.Add(new PolicyError(PolicyErrorCode.BookImageUrlInvalid));
            }
        }

        return errors;
    }
}
