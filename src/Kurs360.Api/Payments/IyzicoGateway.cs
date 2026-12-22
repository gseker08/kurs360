using System.Globalization;
using Iyzipay;
using Iyzipay.Model;
using Iyzipay.Request;
using Microsoft.Extensions.Options;

namespace Kurs360.Api.Payments;

public class IyzicoOptions
{
    public string ApiKey { get; set; } = "";
    public string SecretKey { get; set; } = "";
    /// <summary>Sandbox: https://sandbox-api.iyzipay.com, canlı: https://api.iyzipay.com</summary>
    public string BaseUrl { get; set; } = "https://sandbox-api.iyzipay.com";
    /// <summary>API'nin internetten erişilen https adresi. iyzico callback'i buraya yapar.</summary>
    public string PublicBaseUrl { get; set; } = "";
    /// <summary>iyzico alıcı için TC kimlik no ister; toplamıyorsak kurumun belirleyeceği sabit değer kullanılır.</summary>
    public string DefaultIdentityNumber { get; set; } = "11111111111";
}

public class IyzicoGateway(IOptions<IyzicoOptions> options) : IPaymentGateway
{
    private readonly IyzicoOptions _o = options.Value;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_o.ApiKey) && !string.IsNullOrWhiteSpace(_o.SecretKey) && !string.IsNullOrWhiteSpace(_o.PublicBaseUrl);

    public string CallbackUrl => $"{_o.PublicBaseUrl.TrimEnd('/')}/api/online-payments/callback";

    private Iyzipay.Options Opts => new() { ApiKey = _o.ApiKey, SecretKey = _o.SecretKey, BaseUrl = _o.BaseUrl };
    private static string Money(decimal v) => v.ToString("0.00", CultureInfo.InvariantCulture);

    public async Task<CheckoutStart> StartAsync(CheckoutRequest r, CancellationToken ct)
    {
        var buyerName = $"{r.Buyer.FirstName} {r.Buyer.LastName}".Trim();
        var address = new Address { ContactName = buyerName, City = "Istanbul", Country = "Turkey", Description = "Adres belirtilmedi" };
        var request = new CreateCheckoutFormInitializeRequest
        {
            Locale = Locale.TR.ToString(),
            ConversationId = r.ConversationId,
            Price = Money(r.Amount),
            PaidPrice = Money(r.Amount),
            Currency = Currency.TRY.ToString(),
            BasketId = r.ItemId,
            PaymentGroup = PaymentGroup.PRODUCT.ToString(),
            CallbackUrl = r.CallbackUrl,
            Buyer = new Buyer
            {
                Id = r.Buyer.Id, Name = r.Buyer.FirstName, Surname = r.Buyer.LastName, Email = r.Buyer.Email,
                GsmNumber = r.Buyer.Phone, IdentityNumber = _o.DefaultIdentityNumber, Ip = r.Buyer.Ip,
                RegistrationAddress = address.Description, City = address.City, Country = address.Country,
            },
            ShippingAddress = address,
            BillingAddress = address,
            BasketItems =
            [
                new BasketItem
                {
                    Id = r.ItemId, Name = r.ItemName, Category1 = "Egitim", ItemType = BasketItemType.VIRTUAL.ToString(), Price = Money(r.Amount)
                }
            ],
        };

        var res = await Task.Run(() => CheckoutFormInitialize.Create(request, Opts), ct);
        return res.Status == "success"
            ? new CheckoutStart(true, res.Token, res.PaymentPageUrl, null)
            : new CheckoutStart(false, null, null, res.ErrorMessage);
    }

    public async Task<CheckoutResult> RetrieveAsync(string token, CancellationToken ct)
    {
        var res = await Task.Run(() => CheckoutForm.Retrieve(new RetrieveCheckoutFormRequest { Token = token }, Opts), ct);
        var paid = res.Status == "success" && string.Equals(res.PaymentStatus, "SUCCESS", StringComparison.OrdinalIgnoreCase);
        var amount = decimal.TryParse(res.PaidPrice, NumberStyles.Number, CultureInfo.InvariantCulture, out var a) ? a : 0m;
        return new CheckoutResult(paid, amount, res.ConversationId, paid ? null : res.ErrorMessage ?? "Ödeme tamamlanmadı.");
    }
}
