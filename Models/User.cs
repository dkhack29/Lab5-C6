namespace Lab5.Models;

public class User
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

public class RegisterRequest
{
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

public class UserResponse
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

public class HtmlContentRequest
{
    public string HtmlContent { get; set; } = string.Empty;
}

public class HtmlContentResponse
{
    public int Id { get; set; }
    public string OriginalContent { get; set; } = string.Empty;
    public string SanitizedContent { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

