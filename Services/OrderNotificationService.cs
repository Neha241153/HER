using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using HER.Models;

namespace HER.Services;

public sealed record OrderNotificationResult(bool EmailSent, bool SmsSent);

public sealed class OrderNotificationService
{
    private readonly GmailEmailSender _emailSender;
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;
    private readonly ILogger<OrderNotificationService> _logger;

    public OrderNotificationService(
        GmailEmailSender emailSender,
        HttpClient httpClient,
        IConfiguration configuration,
        ILogger<OrderNotificationService> logger)
    {
        _emailSender = emailSender;
        _httpClient = httpClient;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<OrderNotificationResult> SendOrderConfirmationAsync(Order order, int orderId)
    {
        var orderReference = $"#HER-{orderId:D6}";
        var emailSent = false;
        var smsSent = false;

        try
        {
            await _emailSender.SendOrderConfirmationAsync(
                order.Email,
                order.FullName,
                orderReference,
                order.TotalAmount);
            emailSent = true;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Could not send the confirmation email for order {OrderId}.", orderId);
        }

        try
        {
            await SendSmsAsync(order.PhoneNumber, orderReference, order.TotalAmount);
            smsSent = true;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Could not send the confirmation text for order {OrderId}.", orderId);
        }

        return new OrderNotificationResult(emailSent, smsSent);
    }

    private async Task SendSmsAsync(string phoneNumber, string orderReference, decimal totalAmount)
    {
        var accountSid = _configuration["SmsSettings:TwilioAccountSid"];
        var authToken = _configuration["SmsSettings:TwilioAuthToken"];
        var fromNumber = _configuration["SmsSettings:TwilioFromNumber"];

        if (string.IsNullOrWhiteSpace(accountSid)
            || string.IsNullOrWhiteSpace(authToken)
            || string.IsNullOrWhiteSpace(fromNumber))
        {
            throw new InvalidOperationException("Twilio SMS settings are missing.");
        }

        var recipient = NormalizePhoneNumber(phoneNumber);
        var requestUri = $"https://api.twilio.com/2010-04-01/Accounts/{Uri.EscapeDataString(accountSid)}/Messages.json";
        using var request = new HttpRequestMessage(HttpMethod.Post, requestUri);
        var credentials = Convert.ToBase64String(Encoding.ASCII.GetBytes($"{accountSid}:{authToken}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);
        request.Content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["To"] = recipient,
            ["From"] = fromNumber,
            ["Body"] = $"Your HER. order {orderReference} is confirmed. Total: Rs. {totalAmount:N0}. Thank you!"
        });

        using var response = await _httpClient.SendAsync(request);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"Twilio rejected the order confirmation text with status {(int)response.StatusCode}.",
                null,
                response.StatusCode);
        }
    }

    private static string NormalizePhoneNumber(string phoneNumber)
    {
        var normalized = Regex.Replace(phoneNumber.Trim(), @"[^\d+]", "");
        if (normalized.StartsWith("00", StringComparison.Ordinal))
        {
            normalized = $"+{normalized[2..]}";
        }
        else if (!normalized.StartsWith('+') && normalized.StartsWith("03", StringComparison.Ordinal)
            && normalized.Length == 11)
        {
            normalized = $"+92{normalized[1..]}";
        }

        if (!Regex.IsMatch(normalized, @"^\+[1-9]\d{7,14}$"))
        {
            throw new InvalidOperationException("The order phone number must be a valid international number or a Pakistani mobile number.");
        }

        return normalized;
    }
}
