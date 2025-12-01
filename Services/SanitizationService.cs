using Ganss.Xss;
using Lab5.Models;

namespace Lab5.Services;

public class SanitizationService
{
    private readonly HtmlSanitizer _htmlSanitizer;
    private readonly ILogger<SanitizationService> _logger;

    public SanitizationService(ILogger<SanitizationService> logger)
    {
        _logger = logger;
        _htmlSanitizer = new HtmlSanitizer();

        _htmlSanitizer.AllowedTags.Clear();
        _htmlSanitizer.AllowedAttributes.Clear();
        _htmlSanitizer.AllowedCssProperties.Clear();
    }

    public RegisterRequest SanitizeRegistration(RegisterRequest request)
    {
        if (request == null)
        {
            return request!;
        }

        var sanitized = new RegisterRequest
        {
            Username = SanitizeUsername(request.Username),
            Email = SanitizeEmail(request.Email),
            Password = request.Password
        };

        if (request.Username != sanitized.Username || request.Email != sanitized.Email)
        {
            _logger.LogWarning(
                "Input sanitization detected and removed potentially malicious content. " +
                "Original Username: {OriginalUsername}, Sanitized Username: {SanitizedUsername}, " +
                "Original Email: {OriginalEmail}, Sanitized Email: {SanitizedEmail}",
                request.Username, sanitized.Username, request.Email, sanitized.Email);
        }

        return sanitized;
    }

    public string SanitizeUsername(string username)
    {
        if (string.IsNullOrWhiteSpace(username))
        {
            return username;
        }

        var sanitized = _htmlSanitizer.Sanitize(username);
        
        sanitized = System.Text.RegularExpressions.Regex.Replace(
            sanitized,
            @"<script[^>]*>.*?</script>",
            "",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | 
            System.Text.RegularExpressions.RegexOptions.Singleline);

        return sanitized.Trim();
    }

    public string SanitizeEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return email;
        }

        var sanitized = _htmlSanitizer.Sanitize(email);
        
        sanitized = System.Text.RegularExpressions.Regex.Replace(
            sanitized,
            @"<script[^>]*>.*?</script>",
            "",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | 
            System.Text.RegularExpressions.RegexOptions.Singleline);

        return sanitized.Trim();
    }

    public string SanitizeHtml(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return input;
        }

        return _htmlSanitizer.Sanitize(input);
    }
}

