using Microsoft.EntityFrameworkCore;
using System.Text;
using Kurs360.Api.Auth;
using Kurs360.Infrastructure;
using Kurs360.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<CurrentUser>();
builder.Services.AddScoped<ITenantProvider>(sp => sp.GetRequiredService<CurrentUser>());
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<TokenService>();
builder.Services.Configure<Kurs360.Api.Payments.IyzicoOptions>(builder.Configuration.GetSection("Iyzico"));
builder.Services.AddSingleton<Kurs360.Api.Payments.IPaymentGateway, Kurs360.Api.Payments.IyzicoGateway>();
builder.Services.Configure<Kurs360.Api.Messaging.WhatsAppOptions>(builder.Configuration.GetSection("WhatsApp"));
builder.Services.AddHttpClient<Kurs360.Api.Messaging.IWhatsAppGateway, Kurs360.Api.Messaging.WhatsAppCloudGateway>();

var jwtSection = builder.Configuration.GetSection(JwtOptions.Section);
builder.Services.Configure<JwtOptions>(jwtSection);
var jwt = jwtSection.Get<JwtOptions>() ?? new JwtOptions();
if (jwt.Key.Length < 32)
    throw new InvalidOperationException("Jwt:Key en az 32 karakter olmalı (user-secrets veya ortam değişkeni ile verin).");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false;
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
            NameClaimType = System.Security.Claims.ClaimTypes.Name,
            RoleClaimType = System.Security.Claims.ClaimTypes.Role
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "Kurs360 API", Version = "v1" });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT", In = ParameterLocation.Header
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        { new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } }, [] }
    });
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();

    // Geliştirmede veritabanı ilk çalıştırmada kendiliğinden oluşur/güncellenir (üretimde migration elle uygulanır).
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<Kurs360.Infrastructure.Persistence.Kurs360DbContext>().Database.Migrate();
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseMiddleware<AccountAccessMiddleware>();
app.UseAuthorization();
app.MapControllers();

app.Run();

public partial class Program;
