using Lab5.Data;
using Lab5.Middleware;
using Lab5.Models;
using Lab5.Services;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<DatabaseContext>();
builder.Services.AddScoped<ValidationService>();
builder.Services.AddScoped<SanitizationService>();
builder.Services.AddOpenApi();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    options.SerializerOptions.WriteIndented = true;
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<DatabaseContext>();
    try
    {
        await dbContext.InitializeDatabaseAsync();
    }
    catch (Exception ex)
    {
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "Failed to initialize database. Please check your connection string.");
    }
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "Lab5 API v1");
        options.RoutePrefix = "swagger";
    });
}

app.UseMiddleware<RateLimitingMiddleware>();

app.UseHttpsRedirection();

app.MapGet("/public", () =>
{
    return Results.Ok(new
    {
        message = "This is a public endpoint",
        timestamp = DateTime.UtcNow
    });
})
.WithName("GetPublic")
.WithTags("Public")
.Produces(200)
.Produces(429);

app.MapGet("/premium", (HttpContext context) =>
{
    var userRole = context.Request.Headers["X-User-Role"].ToString();
    var hasPremiumRole = userRole.Equals("Premium", StringComparison.OrdinalIgnoreCase);

    if (!hasPremiumRole)
    {
        return Results.Unauthorized();
    }

    return Results.Ok(new
    {
        message = "This is a premium endpoint",
        timestamp = DateTime.UtcNow
    });
})
.WithName("GetPremium")
.WithTags("Premium")
.Produces(200)
.Produces(401)
.Produces(429);

app.MapPost("/register", async (
    RegisterRequest request,
    DatabaseContext dbContext,
    ValidationService validationService,
    SanitizationService sanitizationService,
    ILogger<Program> logger) =>
{
    var (isValid, errorMessage) = validationService.ValidateRegistration(request);
    if (!isValid)
    {
        return Results.BadRequest(new { error = errorMessage });
    }

    var sanitizedRequest = sanitizationService.SanitizeRegistration(request);

    var userExists = await dbContext.UserExistsAsync(sanitizedRequest.Username, sanitizedRequest.Email);
    if (userExists)
    {
        return Results.Conflict(new { error = "Username or email already exists." });
    }

    var hashedPassword = BCrypt.Net.BCrypt.HashPassword(sanitizedRequest.Password, BCrypt.Net.BCrypt.GenerateSalt());

    var user = new User
    {
        Username = sanitizedRequest.Username,
        Email = sanitizedRequest.Email,
        Password = hashedPassword,
        CreatedAt = DateTime.UtcNow
    };

    var createdUser = await dbContext.CreateUserAsync(user);
    if (createdUser == null)
    {
        logger.LogError("Failed to create user: {Username}", sanitizedRequest.Username);
        return Results.StatusCode(500);
    }

    logger.LogInformation("User registered successfully: {Username}, {Email}", 
        createdUser.Username, createdUser.Email);

    var response = new UserResponse
    {
        Id = createdUser.Id,
        Username = createdUser.Username,
        Email = createdUser.Email,
        CreatedAt = createdUser.CreatedAt
    };

    return Results.Created($"/users/{createdUser.Id}", response);
})
.WithName("RegisterUser")
.WithTags("Authentication")
.Produces<UserResponse>(201)
.Produces(400)
.Produces(409)
.Produces(500)
.Accepts<RegisterRequest>("application/json");

app.MapGet("/users", async (DatabaseContext dbContext, ILogger<Program> logger) =>
{
    try
    {
        var users = await dbContext.GetAllUsersAsync();
        logger.LogInformation("Retrieved {Count} users", users.Count);
        return Results.Ok(users);
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Error retrieving users");
        return Results.StatusCode(500);
    }
})
.WithName("GetUsers")
.WithTags("Users")
.Produces<List<UserResponse>>(200)
.Produces(429)
.Produces(500);

app.MapPost("/sanitize-html", async (
    HtmlContentRequest request,
    DatabaseContext dbContext,
    SanitizationService sanitizationService,
    ILogger<Program> logger) =>
{
    if (request == null || string.IsNullOrWhiteSpace(request.HtmlContent))
    {
        return Results.BadRequest(new { error = "HTML content is required." });
    }

    var sanitizedContent = sanitizationService.SanitizeHtml(request.HtmlContent);
    
    logger.LogInformation(
        "HTML sanitization: Original length: {OriginalLength}, Sanitized length: {SanitizedLength}",
        request.HtmlContent.Length, sanitizedContent.Length);

    if (request.HtmlContent != sanitizedContent)
    {
        logger.LogWarning(
            "XSS content detected and sanitized. Original: {Original}, Sanitized: {Sanitized}",
            request.HtmlContent.Substring(0, Math.Min(100, request.HtmlContent.Length)),
            sanitizedContent.Substring(0, Math.Min(100, sanitizedContent.Length)));
    }

    var savedContent = await dbContext.SaveHtmlContentAsync(request.HtmlContent, sanitizedContent);
    if (savedContent == null)
    {
        logger.LogError("Failed to save HTML content");
        return Results.StatusCode(500);
    }

    return Results.Ok(new
    {
        id = savedContent.Id,
        originalContent = savedContent.OriginalContent,
        sanitizedContent = savedContent.SanitizedContent,
        createdAt = savedContent.CreatedAt,
        message = "HTML content sanitized and saved successfully."
    });
})
.WithName("SanitizeHtml")
.WithTags("Sanitization")
.Produces(200)
.Produces(400)
.Produces(500)
.Accepts<HtmlContentRequest>("application/json");

app.Run();
