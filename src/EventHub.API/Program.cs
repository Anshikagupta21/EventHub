using System.Text;
using EventHub.API.Auth;
using EventHub.API.Bookings;
using EventHub.API.Events;
using EventHub.Application.Bookings;
using EventHub.Application.Events;
using EventHub.Infrastructure;
using EventHub.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddScoped<JwtTokenService>();
builder.Services.AddScoped<IEventService, EventService>();
builder.Services.AddScoped<IBookingService, BookingService>();

var jwtSection = builder.Configuration.GetSection("Jwt");
var jwtKey = jwtSection["Key"];
var jwtIssuer = jwtSection["Issuer"];
var jwtAudience = jwtSection["Audience"];

if (string.IsNullOrWhiteSpace(jwtKey) || jwtKey.Length < 32)
{
    throw new InvalidOperationException(
        "JWT configuration is incomplete. Configure Jwt:Key using User Secrets in development or an environment variable in production.");
}

if (string.IsNullOrWhiteSpace(jwtIssuer) || string.IsNullOrWhiteSpace(jwtAudience))
{
    throw new InvalidOperationException(
        "JWT issuer and audience must be configured.");
}

builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
        options.SaveToken = true;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtKey)),
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("SuperAdminOnly",
        policy => policy.RequireRole(RoleNames.SuperAdmin));
    options.AddPolicy("EventOrganiserOnly",
        policy => policy.RequireRole(RoleNames.EventOrganiser));
    options.AddPolicy("ParticipantOnly",
        policy => policy.RequireRole(RoleNames.Participant));
});

builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();

app.MapAuthEndpoints();
app.MapUserManagementEndpoints();
app.MapEventEndpoints();
app.MapBookingEndpoints();

using (var scope = app.Services.CreateScope())
{
    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

    foreach (var roleName in new[]
    {
        RoleNames.SuperAdmin,
        RoleNames.EventOrganiser,
        RoleNames.Participant
    })
    {
        if (!await roleManager.RoleExistsAsync(roleName))
        {
            var roleResult = await roleManager.CreateAsync(new IdentityRole(roleName));
            if (!roleResult.Succeeded)
            {
                var description = string.Join("; ",
                    roleResult.Errors.Select(error => error.Description));
                throw new InvalidOperationException(
                    $"Could not seed role '{roleName}': {description}");
            }
        }
    }

    if (app.Environment.IsDevelopment())
    {
        var superAdminEmail = Environment.GetEnvironmentVariable(
            "EVENTHUB_BOOTSTRAP_SUPERADMIN_EMAIL");

        if (!string.IsNullOrWhiteSpace(superAdminEmail))
        {
            var userManager = scope.ServiceProvider
                .GetRequiredService<UserManager<ApplicationUser>>();
            var user = await userManager.FindByEmailAsync(superAdminEmail.Trim());
            if (user is null)
            {
                throw new InvalidOperationException(
                    "No registered user was found for EVENTHUB_BOOTSTRAP_SUPERADMIN_EMAIL.");
            }

            if (!await userManager.IsInRoleAsync(user, RoleNames.SuperAdmin))
            {
                var result = await userManager.AddToRoleAsync(user, RoleNames.SuperAdmin);
                if (!result.Succeeded)
                {
                    var description = string.Join("; ",
                        result.Errors.Select(error => error.Description));
                    throw new InvalidOperationException(
                        $"Could not assign the SuperAdmin role to the configured user: {description}");
                }
            }
        }
    }
}

app.Run();
