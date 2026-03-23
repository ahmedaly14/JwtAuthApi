using System.Text;
using AspNetCoreRateLimit;
using JwtAuthApi.Configurations;
using JwtAuthApi.Data;
using JwtAuthApi.Middleware;
using JwtAuthApi.Models;
using JwtAuthApi.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Serilog;

// ── Bootstrap Serilog immediately so startup errors are captured ──────────────
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

Log.Information("Starting JwtAuthApi...");

try
{
    var builder = WebApplication.CreateBuilder(args);

    // ── Serilog ────────────────────────────────────────────────────────────────
    builder.Host.UseSerilog((context, services, configuration) =>
        configuration.ReadFrom.Configuration(context.Configuration)
                     .ReadFrom.Services(services)
                     .Enrich.FromLogContext());

    // ── Configuration binding ──────────────────────────────────────────────────
    builder.Services.Configure<JwtSettings>(
        builder.Configuration.GetSection(JwtSettings.SectionName));
    builder.Services.Configure<EmailSettings>(
        builder.Configuration.GetSection(EmailSettings.SectionName));
    builder.Services.Configure<GoogleAuthSettings>(
        builder.Configuration.GetSection(GoogleAuthSettings.SectionName));

    // ── Database ───────────────────────────────────────────────────────────────
    builder.Services.AddDbContext<ApplicationDbContext>(options =>
        options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection"),
            sql => sql.EnableRetryOnFailure()));

    // ── ASP.NET Core Identity ──────────────────────────────────────────────────
    builder.Services
        .AddIdentity<ApplicationUser, IdentityRole>(options =>
        {
            // Password
            options.Password.RequiredLength         = 8;
            options.Password.RequireDigit            = true;
            options.Password.RequireUppercase        = true;
            options.Password.RequireLowercase        = true;
            options.Password.RequireNonAlphanumeric  = true;

            // Lockout
            options.Lockout.DefaultLockoutTimeSpan  = TimeSpan.FromMinutes(5);
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.AllowedForNewUsers       = true;

            // User
            options.User.RequireUniqueEmail          = true;

            // Sign-in (email confirmation enforced manually in controller)
            options.SignIn.RequireConfirmedEmail      = false;
        })
        .AddEntityFrameworkStores<ApplicationDbContext>()
        .AddDefaultTokenProviders();

    // ── JWT Authentication ─────────────────────────────────────────────────────
    var jwtSettings = builder.Configuration
        .GetSection(JwtSettings.SectionName)
        .Get<JwtSettings>()!;

    builder.Services
        .AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme    = JwtBearerDefaults.AuthenticationScheme;
        })
        .AddJwtBearer(options =>
        {
            options.SaveToken = true;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer           = true,
                ValidateAudience         = true,
                ValidateLifetime         = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer              = jwtSettings.Issuer,
                ValidAudience            = jwtSettings.Audience,
                IssuerSigningKey         = new SymmetricSecurityKey(
                    Encoding.UTF8.GetBytes(jwtSettings.Key)),
                ClockSkew                = TimeSpan.Zero  // Remove default 5-min tolerance
            };

            options.Events = new JwtBearerEvents
            {
                OnAuthenticationFailed = context =>
                {
                    Log.Warning("JWT authentication failed: {Error}", context.Exception.Message);
                    return Task.CompletedTask;
                },
                OnTokenValidated = context =>
                {
                    Log.Debug("JWT validated for {User}.", context.Principal?.Identity?.Name);
                    return Task.CompletedTask;
                }
            };
        });

    builder.Services.AddAuthorization();

    // ── Rate Limiting (AspNetCoreRateLimit) ────────────────────────────────────
    builder.Services.AddMemoryCache();
    builder.Services.Configure<IpRateLimitOptions>(
        builder.Configuration.GetSection("IpRateLimiting"));
    builder.Services.Configure<IpRateLimitPolicies>(
        builder.Configuration.GetSection("IpRateLimitPolicies"));
    builder.Services.AddInMemoryRateLimiting();
    builder.Services.AddSingleton<IRateLimitConfiguration, RateLimitConfiguration>();

    // ── Application Services ───────────────────────────────────────────────────
    builder.Services.AddScoped<IJwtTokenService,   JwtTokenService>();
    builder.Services.AddScoped<IEmailService,      EmailService>();
    builder.Services.AddScoped<IGoogleAuthService, GoogleAuthService>();

    // ── Controllers + JSON ─────────────────────────────────────────────────────
    builder.Services.AddControllers()
        .AddJsonOptions(opts =>
            opts.JsonSerializerOptions.PropertyNamingPolicy =
                System.Text.Json.JsonNamingPolicy.CamelCase);

    builder.Services.AddEndpointsApiExplorer();

    // ── Swagger / OpenAPI ──────────────────────────────────────────────────────
    builder.Services.AddSwaggerGen(c =>
    {
        c.SwaggerDoc("v1", new OpenApiInfo
        {
            Title       = "JWT Auth API",
            Version     = "v1",
            Description = "ASP.NET Core 8 Web API with JWT Authentication, Roles, Refresh Tokens, Google OAuth and more."
        });

        // Bearer token support (lock icon)
        var securityScheme = new OpenApiSecurityScheme
        {
            Name         = "Authorization",
            Description  = "Enter: **Bearer &lt;your-token&gt;**",
            In           = ParameterLocation.Header,
            Type         = SecuritySchemeType.Http,
            Scheme       = "bearer",
            BearerFormat = "JWT",
            Reference    = new OpenApiReference
            {
                Type = ReferenceType.SecurityScheme,
                Id   = JwtBearerDefaults.AuthenticationScheme
            }
        };

        c.AddSecurityDefinition(JwtBearerDefaults.AuthenticationScheme, securityScheme);
        c.AddSecurityRequirement(new OpenApiSecurityRequirement
        {
            { securityScheme, Array.Empty<string>() }
        });

        // Include XML comments if available
        var xmlFile = $"{System.Reflection.Assembly.GetExecutingAssembly().GetName().Name}.xml";
        var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
        if (File.Exists(xmlPath))
            c.IncludeXmlComments(xmlPath);
    });

    // ── CORS (adjust origins for production) ──────────────────────────────────
    builder.Services.AddCors(options =>
        options.AddDefaultPolicy(policy =>
            policy.AllowAnyOrigin()
                  .AllowAnyMethod()
                  .AllowAnyHeader()));

    // ════════════════════════════════════════════════════════════════════════════
    var app = builder.Build();
    // ════════════════════════════════════════════════════════════════════════════

    // ── Seed roles & admin account ─────────────────────────────────────────────
    await RoleSeeder.SeedAsync(app.Services);

    // ── HTTP Pipeline ──────────────────────────────────────────────────────────
    app.UseMiddleware<ExceptionHandlingMiddleware>();

    if (app.Environment.IsDevelopment())
    {
        app.UseSwagger();
        app.UseSwaggerUI(c =>
        {
            c.SwaggerEndpoint("/swagger/v1/swagger.json", "JWT Auth API v1");
            c.RoutePrefix = string.Empty;   // Serve Swagger at the root
        });
    }

    app.UseSerilogRequestLogging(opts =>
    {
        opts.MessageTemplate =
            "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.0000} ms";
    });

    app.UseIpRateLimiting();

    app.UseHttpsRedirection();
    app.UseCors();
    app.UseAuthentication();
    app.UseAuthorization();

    app.MapControllers();

    Log.Information("JwtAuthApi started successfully.");
    await app.RunAsync();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "JwtAuthApi terminated unexpectedly.");
}
finally
{
    Log.CloseAndFlush();
}
