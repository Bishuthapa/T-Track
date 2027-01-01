using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Hosting.WindowsServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;
using Serilog;
using TTrack.API.Modules.Accounts.Queries;
using TTrack.API.Modules.Accounts.Services;
using TTrack.API.Modules.Budgets.Queries;
using TTrack.API.Modules.Budgets.Services;
using TTrack.API.Modules.Categories.Services;
using TTrack.API.Modules.Reports.Queries;
using TTrack.API.Modules.Transactions.Services;
using TTrack.API.Platform;
using TTrack.API.Platform.Auth;
using TTrack.API.Platform.Data;
using TTrack.API.Platform.Errors;
using TTrack.API.Platform.Household;
using TTrack.API.Platform.Time;

// A Windows service starts in C:\Windows\System32. Relative paths (the Serilog file "logs/ttrack-.log") resolve
// against the working directory, so point it at the app folder first. Only for the service: under `dotnet run`
// the working directory is the project folder, which is also the content root.
if (WindowsServiceHelpers.IsWindowsService())
    Directory.SetCurrentDirectory(AppContext.BaseDirectory);

var builder = WebApplication.CreateBuilder(args);

// Runs as a Windows service on the home PC (DEPLOYMENT.md); a no-op when started from a terminal.
builder.Host.UseWindowsService(o => o.ServiceName = builder.Configuration["ServiceName"] ?? "TTrack");
builder.Host.UseSerilog((ctx, log) => log.ReadFrom.Configuration(ctx.Configuration));

// ---- Options ----------------------------------------------------------------------------------------------
builder.Services.Configure<AuthOptions>(builder.Configuration.GetSection(AuthOptions.Section));
var jwt = builder.Configuration.GetSection(JwtOptions.Section).Get<JwtOptions>() ?? new JwtOptions();
if (string.IsNullOrWhiteSpace(jwt.SigningKey))
{
    if (!builder.Environment.IsDevelopment())
        throw new InvalidOperationException("Jwt:SigningKey is not set. Set the environment variable Jwt__SigningKey (at least 32 characters).");
    // Dev convenience: a throwaway key, so sign-ins don't survive an API restart. Use `dotnet user-secrets set Jwt:SigningKey ...` to keep them.
    jwt.SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
}
if (jwt.SigningKey.Length < 32) throw new InvalidOperationException("Jwt:SigningKey must be at least 32 characters.");
builder.Services.Configure<JwtOptions>(o =>
{
    builder.Configuration.GetSection(JwtOptions.Section).Bind(o);
    o.SigningKey = jwt.SigningKey;
});

// ---- Data -------------------------------------------------------------------------------------------------
var connection = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("ConnectionStrings:Default is not set.");
builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlServer(connection));
builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentMember, HttpCurrentMember>();

// ---- Identity + JWT ---------------------------------------------------------------------------------------
builder.Services.AddIdentityCore<AppUser>(o =>
    {
        o.User.RequireUniqueEmail = true;
        o.Password.RequiredLength = 8;
        o.Password.RequireDigit = false;
        o.Password.RequireLowercase = false;
        o.Password.RequireUppercase = false;
        o.Password.RequireNonAlphanumeric = false;
        o.Password.RequiredUniqueChars = 4;
        o.Lockout.AllowedForNewUsers = true;
        o.Lockout.MaxFailedAccessAttempts = 5;
        o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    })
    .AddEntityFrameworkStores<AppDbContext>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false;
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = TokenService.SigningKey(jwt),
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = TokenClaims.Name,
            RoleClaimType = TokenClaims.Role,
        };
        o.Events = new JwtBearerEvents
        {
            // A deactivated member is locked out at once, not after the token expires; the role always comes
            // from the database so a demoted owner loses owner rights immediately (AUTH-AND-SETTINGS D5/D6).
            OnTokenValidated = async ctx =>
            {
                var userId = ctx.Principal?.FindFirst(TokenClaims.UserId)?.Value;
                _ = int.TryParse(ctx.Principal?.FindFirst(TokenClaims.HouseholdId)?.Value, out var householdId);
                var db = ctx.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                var member = await db.HouseholdMembers.IgnoreQueryFilters()
                    .Where(m => m.UserId == userId && m.HouseholdId == householdId && m.IsActive && !m.IsDeleted)
                    .Select(m => new { m.Role })
                    .SingleOrDefaultAsync(ctx.HttpContext.RequestAborted);
                if (member is null)
                {
                    ctx.Fail("Member is not active.");
                    return;
                }
                var identity = (ClaimsIdentity)ctx.Principal!.Identity!;
                foreach (var claim in identity.FindAll(TokenClaims.Role).ToList()) identity.RemoveClaim(claim);
                identity.AddClaim(new Claim(TokenClaims.Role, member.Role.ToString()));
            },
        };
    });

builder.Services.AddAuthorization(o =>
{
    // Secure by default: an endpoint that forgets [Authorize] is still protected. Public ones opt out explicitly.
    o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
});

var authLimit = builder.Configuration.GetSection(AuthOptions.Section).Get<AuthOptions>()?.RateLimitPerMinute ?? 10;
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy(RateLimits.Auth, http => RateLimitPartition.GetFixedWindowLimiter(
        RateLimits.PartitionKey(http),
        _ => new FixedWindowRateLimiterOptions { PermitLimit = authLimit, Window = TimeSpan.FromMinutes(1) }));
});

// ---- App services -----------------------------------------------------------------------------------------
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IHouseholdService, HouseholdService>();
builder.Services.AddScoped<IHouseholdInfo, HouseholdInfo>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<ILedgerQueries, LedgerQueries>();
builder.Services.AddScoped<IAccountService, AccountService>();
builder.Services.AddScoped<ITransactionMapper, TransactionMapper>();
builder.Services.AddScoped<ITransactionService, TransactionService>();
builder.Services.AddScoped<ITagService, TagService>();
builder.Services.AddScoped<IReportQueries, ReportQueries>();
builder.Services.AddScoped<IBudgetQueries, BudgetQueries>();
builder.Services.AddScoped<IBudgetService, BudgetService>();
builder.Services.AddValidatorsFromAssemblyContaining<Program>();

// ---- HTTP -------------------------------------------------------------------------------------------------
builder.Services.AddControllers(o => o.Filters.Add<ValidationFilter>())
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<AppExceptionHandler>();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");
builder.Services.Configure<ForwardedHeadersOptions>(o =>
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto); // tailscale serve on loopback

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate(); // dev only — prod uses the idempotent script (DB-MIGRATIONS.md)
}

app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseSerilogRequestLogging();

// Production: the built frontend lives in wwwroot and is served from the same origin (no CORS).
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health").AllowAnonymous();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference().AllowAnonymous(); // /scalar/v1
}

// SPA fallback for client-side routes (/settings/household …). `nonfile` keeps it off real files such as
// /assets/app.js — otherwise routing picks this endpoint first and the static-file middleware stands aside.
// The regex keeps it off /api so a mistyped API route is never answered with the app's HTML.
app.MapFallbackToFile("{*path:nonfile:regex(^(?!api/).*$)}", "index.html").AllowAnonymous();

app.Run();

public partial class Program;
