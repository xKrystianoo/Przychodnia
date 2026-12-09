using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Przychodnia.Application;
using Przychodnia.Domain;
using Przychodnia.Infrastructure;
using Przychodnia.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "Przychodnia API", Version = "v1" });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddCors(options =>
{
    options.AddPolicy("ui", policy => policy
        .WithOrigins("http://localhost:5173", "http://127.0.0.1:5173")
        .AllowAnyHeader()
        .AllowAnyMethod());
});

var jwtKey = builder.Configuration["Jwt:Key"] ?? throw new InvalidOperationException("Brak Jwt:Key.");
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "przychodnia";
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.MapInboundClaims = false;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidIssuer = jwtIssuer,
        ValidateAudience = true,
        ValidAudience = jwtIssuer,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromMinutes(1),
        RoleClaimType = "role",
        NameClaimType = "name"
    };
});
builder.Services.AddAuthorization();

var app = builder.Build();
await PrepareDatabase(app);

app.UseCors("ui");

app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (SlotAlreadyBookedException exception)
    {
        await WriteError(context, StatusCodes.Status409Conflict, exception.Message);
    }
    catch (DomainException exception)
    {
        await WriteError(context, StatusCodes.Status400BadRequest, exception.Message);
    }
    catch (NotFoundException exception)
    {
        await WriteError(context, StatusCodes.Status404NotFound, exception.Message);
    }
    catch (ForbiddenException exception)
    {
        await WriteError(context, StatusCodes.Status403Forbidden, exception.Message);
    }
    catch (DbUpdateException exception)
    {
        LogFailure(context, exception);
        await WriteError(context, StatusCodes.Status500InternalServerError, SaveFailureMessage(exception));
    }
    catch (Exception exception) when (!context.Response.HasStarted)
    {
        LogFailure(context, exception);
        await WriteError(context, StatusCodes.Status500InternalServerError, exception.Message);
    }
});

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();

static async Task WriteError(HttpContext context, int status, string message)
{
    if (context.Response.HasStarted)
    {
        return;
    }

    context.Response.StatusCode = status;
    context.Response.ContentType = "application/json; charset=utf-8";
    await context.Response.WriteAsJsonAsync(new { error = message });
}

static void LogFailure(HttpContext context, Exception exception)
{
    var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Przychodnia.Api");
    logger.LogError(exception, "Błąd API {Method} {Path}", context.Request.Method, context.Request.Path);
}

static string SaveFailureMessage(Exception exception)
{
    var root = exception;
    while (root.InnerException is not null)
    {
        root = root.InnerException;
    }

    if (root.Message.Contains("FK_appointments_patients_PatientId", StringComparison.Ordinal))
    {
        return "To konto pacjenta nie jest w bazie. Wyloguj się i zaloguj ponownie.";
    }

    if (root.Message.Contains("IX_users_Email", StringComparison.Ordinal))
    {
        return "Ten adres e-mail jest już używany.";
    }

    return string.IsNullOrWhiteSpace(root.Message)
        ? "Nie udało się zapisać wizyty."
        : root.Message;
}

static async Task PrepareDatabase(WebApplication app)
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<ClinicDbContext>();
    for (var attempt = 1; attempt <= 30; attempt++)
    {
        try
        {
            await db.Database.OpenConnectionAsync();
            await db.Database.CloseConnectionAsync();
            break;
        }
        catch (Exception) when (attempt < 30)
        {
            await Task.Delay(TimeSpan.FromSeconds(1));
        }
    }

    await db.Database.EnsureCreatedAsync();
    await db.Database.ExecuteSqlRawAsync("""
        ALTER TABLE users ADD COLUMN IF NOT EXISTS "AvatarData" text;
        ALTER TABLE patients ADD COLUMN IF NOT EXISTS "Phone" character varying(40) NOT NULL DEFAULT '';
        ALTER TABLE patients ADD COLUMN IF NOT EXISTS "DateOfBirth" date;
        ALTER TABLE time_slots ADD COLUMN IF NOT EXISTS "HeldByPatientId" uuid;
        ALTER TABLE time_slots ADD COLUMN IF NOT EXISTS "HeldUntil" timestamp with time zone;
        ALTER TABLE time_slots ADD COLUMN IF NOT EXISTS "IsClosed" boolean NOT NULL DEFAULT false;
        ALTER TABLE time_slots ADD COLUMN IF NOT EXISTS "Note" character varying(200);
        ALTER TABLE doctors ADD COLUMN IF NOT EXISTS "VisitPrice" numeric(8,2) NOT NULL DEFAULT 150;
        CREATE TABLE IF NOT EXISTS reviews (
            "Id" uuid NOT NULL PRIMARY KEY,
            "PatientId" uuid NOT NULL,
            "DoctorId" uuid NOT NULL,
            "Stars" integer NOT NULL,
            "Text" character varying(1000) NOT NULL,
            "CreatedAt" timestamp with time zone NOT NULL
        );
        CREATE UNIQUE INDEX IF NOT EXISTS "IX_reviews_PatientId_DoctorId" ON reviews ("PatientId", "DoctorId");
        CREATE TABLE IF NOT EXISTS saved_doctors (
            "PatientId" uuid NOT NULL,
            "DoctorId" uuid NOT NULL,
            PRIMARY KEY ("PatientId", "DoctorId")
        );
        """);
    await ClinicSeeder.SeedAsync(db, scope.ServiceProvider.GetRequiredService<IPasswordHasher>());
    await ClinicSeeder.EnsureHorizonAsync(db);
    await ClinicSeeder.EnsureCatalogAsync(db);
}
