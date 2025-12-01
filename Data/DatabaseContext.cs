using Microsoft.Data.SqlClient;
using Lab5.Models;
using System.Data;

namespace Lab5.Data;

public class DatabaseContext
{
    private readonly string _connectionString;
    private readonly ILogger<DatabaseContext> _logger;

    public DatabaseContext(IConfiguration configuration, ILogger<DatabaseContext> logger)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection") 
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
        _logger = logger;
    }

    private async Task EnsureDatabaseExistsAsync()
    {
        var builder = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(_connectionString);
        var databaseName = builder.InitialCatalog;
        var masterConnectionString = _connectionString.Replace($"Database={databaseName}", "Database=master");

        try
        {
            using var masterConnection = new SqlConnection(masterConnectionString);
            await masterConnection.OpenAsync();

            var checkDbSql = $@"
                SELECT COUNT(*) 
                FROM sys.databases 
                WHERE name = @DatabaseName
            ";

            using var checkDbCommand = new SqlCommand(checkDbSql, masterConnection);
            checkDbCommand.Parameters.AddWithValue("@DatabaseName", databaseName);

            var result = await checkDbCommand.ExecuteScalarAsync();
            var exists = result != null && (int)result > 0;

            if (!exists)
            {
                var createDbSql = $@"
                    CREATE DATABASE [{databaseName}]
                ";

                using var createDbCommand = new SqlCommand(createDbSql, masterConnection);
                await createDbCommand.ExecuteNonQueryAsync();
                _logger.LogInformation("Database '{DatabaseName}' created successfully.", databaseName);
            }
            else
            {
                _logger.LogInformation("Database '{DatabaseName}' already exists.", databaseName);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking/creating database '{DatabaseName}'.", databaseName);
            throw;
        }
    }

    public async Task InitializeDatabaseAsync()
    {
        try
        {
            await EnsureDatabaseExistsAsync();

            var createTableSql = @"
                IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[Users]') AND type in (N'U'))
                BEGIN
                    CREATE TABLE [dbo].[Users] (
                        [Id] INT PRIMARY KEY IDENTITY(1,1),
                        [Username] NVARCHAR(50) NOT NULL UNIQUE,
                        [Email] NVARCHAR(100) NOT NULL UNIQUE,
                        [Password] NVARCHAR(100) NOT NULL,
                        [CreatedAt] DATETIME DEFAULT GETDATE()
                    )
                END

                IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[HtmlContents]') AND type in (N'U'))
                BEGIN
                    CREATE TABLE [dbo].[HtmlContents] (
                        [Id] INT PRIMARY KEY IDENTITY(1,1),
                        [OriginalContent] NVARCHAR(MAX) NOT NULL,
                        [SanitizedContent] NVARCHAR(MAX) NOT NULL,
                        [CreatedAt] DATETIME DEFAULT GETDATE()
                    )
                END
            ";

            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();
            using var command = new SqlCommand(createTableSql, connection);
            await command.ExecuteNonQueryAsync();
            _logger.LogInformation("Database and table initialized successfully.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error initializing database.");
            throw;
        }
    }

    public async Task<User?> CreateUserAsync(User user)
    {
        const string sql = @"
            INSERT INTO Users (Username, Email, Password, CreatedAt)
            VALUES (@Username, @Email, @Password, @CreatedAt);
            SELECT CAST(SCOPE_IDENTITY() as int);
        ";

        try
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();
            using var command = new SqlCommand(sql, connection);
            
            command.Parameters.AddWithValue("@Username", user.Username);
            command.Parameters.AddWithValue("@Email", user.Email);
            command.Parameters.AddWithValue("@Password", user.Password);
            command.Parameters.AddWithValue("@CreatedAt", user.CreatedAt);

            var userId = await command.ExecuteScalarAsync();
            if (userId != null && int.TryParse(userId.ToString(), out var id))
            {
                user.Id = id;
                return user;
            }

            return null;
        }
        catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601)
        {
            _logger.LogWarning("Attempted to create user with duplicate username or email: {Username}, {Email}", 
                user.Username, user.Email);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating user.");
            throw;
        }
    }

    public async Task<List<UserResponse>> GetAllUsersAsync()
    {
        const string sql = @"
            SELECT Id, Username, Email, CreatedAt
            FROM Users
            ORDER BY CreatedAt DESC
        ";

        var users = new List<UserResponse>();

        try
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();
            using var command = new SqlCommand(sql, connection);
            using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                users.Add(new UserResponse
                {
                    Id = reader.GetInt32("Id"),
                    Username = reader.GetString("Username"),
                    Email = reader.GetString("Email"),
                    CreatedAt = reader.GetDateTime("CreatedAt")
                });
            }

            return users;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving users.");
            throw;
        }
    }

    public async Task<bool> UserExistsAsync(string username, string email)
    {
        const string sql = @"
            SELECT COUNT(*) 
            FROM Users 
            WHERE Username = @Username OR Email = @Email
        ";

        try
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();
            using var command = new SqlCommand(sql, connection);
            
            command.Parameters.AddWithValue("@Username", username);
            command.Parameters.AddWithValue("@Email", email);

            var count = await command.ExecuteScalarAsync();
            return count != null && Convert.ToInt32(count) > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking if user exists.");
            throw;
        }
    }

    public async Task<HtmlContentResponse?> SaveHtmlContentAsync(string originalContent, string sanitizedContent)
    {
        const string sql = @"
            INSERT INTO HtmlContents (OriginalContent, SanitizedContent, CreatedAt)
            VALUES (@OriginalContent, @SanitizedContent, @CreatedAt);
            SELECT CAST(SCOPE_IDENTITY() as int);
        ";

        try
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();
            using var command = new SqlCommand(sql, connection);
            
            command.Parameters.AddWithValue("@OriginalContent", originalContent);
            command.Parameters.AddWithValue("@SanitizedContent", sanitizedContent);
            command.Parameters.AddWithValue("@CreatedAt", DateTime.UtcNow);

            var id = await command.ExecuteScalarAsync();
            if (id != null && int.TryParse(id.ToString(), out var contentId))
            {
                return new HtmlContentResponse
                {
                    Id = contentId,
                    OriginalContent = originalContent,
                    SanitizedContent = sanitizedContent,
                    CreatedAt = DateTime.UtcNow
                };
            }

            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error saving HTML content.");
            throw;
        }
    }
}

