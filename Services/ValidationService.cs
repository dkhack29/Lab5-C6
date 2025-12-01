using System.Text.RegularExpressions;
using Lab5.Models;

namespace Lab5.Services;

public class ValidationService
{
    private readonly ILogger<ValidationService> _logger;

    private static readonly Regex EmailRegex = new(
        @"^[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex UsernameRegex = new(
        @"^[a-zA-Z0-9_]{3,50}$",
        RegexOptions.Compiled);

    public ValidationService(ILogger<ValidationService> logger)
    {
        _logger = logger;
    }

    public (bool IsValid, string? ErrorMessage) ValidateRegistration(RegisterRequest request)
    {
        if (request == null)
        {
            return (false, "Registration request cannot be null.");
        }

        var usernameValidation = ValidateUsername(request.Username);
        if (!usernameValidation.IsValid)
        {
            return usernameValidation;
        }

        var emailValidation = ValidateEmail(request.Email);
        if (!emailValidation.IsValid)
        {
            return emailValidation;
        }

        var passwordValidation = ValidatePassword(request.Password);
        if (!passwordValidation.IsValid)
        {
            return passwordValidation;
        }

        return (true, null);
    }

    public (bool IsValid, string? ErrorMessage) ValidateUsername(string username)
    {
        if (string.IsNullOrWhiteSpace(username))
        {
            return (false, "Username is required.");
        }

        if (username.Length < 3 || username.Length > 50)
        {
            return (false, "Username must be between 3 and 50 characters.");
        }

        if (!UsernameRegex.IsMatch(username))
        {
            return (false, "Username can only contain letters, numbers, and underscores. No special characters allowed.");
        }

        return (true, null);
    }

    public (bool IsValid, string? ErrorMessage) ValidateEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return (false, "Email is required.");
        }

        if (email.Length > 100)
        {
            return (false, "Email must not exceed 100 characters.");
        }

        if (!EmailRegex.IsMatch(email))
        {
            return (false, "Email format is invalid.");
        }

        return (true, null);
    }

    public (bool IsValid, string? ErrorMessage) ValidatePassword(string password)
    {
        if (string.IsNullOrWhiteSpace(password))
        {
            return (false, "Password is required.");
        }

        if (password.Length < 8)
        {
            return (false, "Password must be at least 8 characters long.");
        }

        if (password.Length > 100)
        {
            return (false, "Password must not exceed 100 characters.");
        }

        bool hasUpper = false;
        bool hasNumber = false;
        bool hasSpecial = false;

        foreach (var ch in password)
        {
            if (char.IsUpper(ch))
                hasUpper = true;
            else if (char.IsDigit(ch))
                hasNumber = true;
            else if (!char.IsLetterOrDigit(ch))
                hasSpecial = true;
        }

        if (!hasUpper)
        {
            return (false, "Password must contain at least one uppercase letter.");
        }

        if (!hasNumber)
        {
            return (false, "Password must contain at least one number.");
        }

        if (!hasSpecial)
        {
            return (false, "Password must contain at least one special character.");
        }

        return (true, null);
    }
}

