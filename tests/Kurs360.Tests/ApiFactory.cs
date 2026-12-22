using Kurs360.Api.Messaging;
using Kurs360.Api.Payments;
using Kurs360.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Kurs360.Tests;

/// <summary>API'yi SQL Server yerine bellek içi SQLite ile ayağa kaldırır.</summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    public FakePaymentGateway Gateway { get; } = new();
    public FakeWhatsAppGateway WhatsApp { get; } = new();

    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Jwt:Key", "test-key-0123456789abcdef0123456789abcdef");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IWhatsAppGateway>();
            services.AddSingleton<IWhatsAppGateway>(WhatsApp);
            services.RemoveAll<IPaymentGateway>();
            services.AddSingleton<IPaymentGateway>(Gateway);
            services.RemoveAll<DbContextOptions<Kurs360DbContext>>();
            _connection.Open();
            services.AddDbContext<Kurs360DbContext>(o => o.UseSqlite(_connection));

            using var scope = services.BuildServiceProvider().CreateScope();
            scope.ServiceProvider.GetRequiredService<Kurs360DbContext>().Database.EnsureCreated();
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        _connection.Dispose();
    }
}

internal static class ServiceCollectionExtensions
{
    public static void RemoveAll<T>(this IServiceCollection services)
    {
        foreach (var d in services.Where(d => d.ServiceType == typeof(T)).ToList()) services.Remove(d);
    }
}

/// <summary>iyzico yerine geçen sahte sağlayıcı: başlatma ve sorgu sonucu testten ayarlanır.</summary>
public class FakePaymentGateway : IPaymentGateway
{
    public bool IsConfigured { get; set; } = true;
    public string CallbackUrl => "https://test.local/api/online-payments/callback";
    public bool StartSucceeds { get; set; } = true;
    public CheckoutRequest? LastRequest { get; private set; }
    public int RetrieveCalls { get; private set; }
    /// <summary>Sorguda dönecek sonuç; null ise son isteğin tutarı ve kimliğiyle başarılı döner.</summary>
    public Func<CheckoutRequest, CheckoutResult>? OnRetrieve { get; set; }
    private readonly Dictionary<string, CheckoutRequest> _byToken = [];

    public Task<CheckoutStart> StartAsync(CheckoutRequest request, CancellationToken ct)
    {
        LastRequest = request;
        if (!StartSucceeds) return Task.FromResult(new CheckoutStart(false, null, null, "hata"));
        var token = "tok-" + Guid.NewGuid();
        _byToken[token] = request;
        return Task.FromResult(new CheckoutStart(true, token, "https://pay.test/" + token, null));
    }

    public Task<CheckoutResult> RetrieveAsync(string token, CancellationToken ct)
    {
        RetrieveCalls++;
        var req = _byToken[token];
        return Task.FromResult(OnRetrieve?.Invoke(req) ?? new CheckoutResult(true, req.Amount, req.ConversationId, null));
    }
}

public class FakeWhatsAppGateway : IWhatsAppGateway
{
    public bool IsConfigured { get; set; } = true;
    public string PaymentTemplate => "odeme_hatirlatma";
    public string LessonTemplate => "ders_hatirlatma";
    public bool Succeeds { get; set; } = true;
    public List<(string To, string Template, string[] Parameters)> Sent { get; } = [];

    public Task<WhatsAppSendResult> SendTemplateAsync(string toNumber, string template, IReadOnlyList<string> bodyParameters, CancellationToken ct)
    {
        Sent.Add((toNumber, template, bodyParameters.ToArray()));
        return Task.FromResult(Succeeds ? new WhatsAppSendResult(true, "wamid.TEST", null) : new WhatsAppSendResult(false, null, "Şablon onaylı değil."));
    }
}
