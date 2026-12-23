
using System.Net;
using HER.Data;
using HER.Models;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using MimeKit;

namespace HER.Services
{
    public class GmailEmailSender : IEmailSender<ApplicationUser>
    {
        private readonly IConfiguration _configuration;

        public GmailEmailSender(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public Task SendConfirmationLinkAsync(
            ApplicationUser user, string email, string confirmationLink)
        {
            var safeLink = WebUtility.HtmlEncode(confirmationLink);

            var html = $@"
                <div style='font-family:Arial,sans-serif;color:#493a35;padding:20px;'>
                    <h1 style='color:#a77c72;'>HER.</h1>
                    <h2>Welcome to HER.</h2>
                    <p>Thank you for creating an account.</p>
                    <a href=""{safeLink}""
                       style='background:#a77c72;color:white;padding:12px 22px;text-decoration:none;'>
                       VERIFY MY EMAIL
                    </a>
                </div>";

            return SendEmailAsync(email, "Verify your HER. account", html);
        }

        public Task SendOrderConfirmationAsync(
            string recipient, string fullName,
            string orderReference, decimal totalAmount)
        {
            var safeName = WebUtility.HtmlEncode(fullName);
            var safeReference = WebUtility.HtmlEncode(orderReference);

            var html = $@"
                <h2>Your HER. order is confirmed</h2>
                <p>Hello {safeName},</p>
                <p>Your order <strong>{safeReference}</strong> has been placed successfully.</p>
                <p>Order total: Rs. {totalAmount:N0}</p>
                <p>Thank you for shopping with HER.</p>";

            return SendEmailAsync(
                recipient,
                $"Your HER. order {orderReference} is confirmed",
                html);
        }

        public Task SendPasswordResetLinkAsync(
            ApplicationUser user, string email, string resetLink)
        {
            var safeLink = WebUtility.HtmlEncode(resetLink);

            var html = $@"
                <h2>Password Reset</h2>
                <p><a href=""{safeLink}"">Reset Password</a></p>";

            return SendEmailAsync(email, "HER. password reset", html);
        }

        public Task SendPasswordResetCodeAsync(
            ApplicationUser user, string email, string resetCode)
        {
            var safeCode = WebUtility.HtmlEncode(resetCode);

            var html = $@"
                <h2>Password Reset</h2>
                <p>Your password reset code is:</p>
                <h3>{safeCode}</h3>";

            return SendEmailAsync(email, "HER. password reset code", html);
        }

        public Task SendNewProductNotificationAsync(
            string recipient,
            string productName,
            string category,
            decimal price,
            string productUrl)
        {
            if (price <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(price),
                    price,
                    "Product price must be greater than zero.");
            }

            var safeName = WebUtility.HtmlEncode(productName);
            var safeCategory = WebUtility.HtmlEncode(category);
            var safeUrl = WebUtility.HtmlEncode(productUrl);

            var formattedPrice = price.ToString("N0");

            var html = $@"
                <div style='font-family:Arial,sans-serif;
                            color:#493a35;
                            max-width:600px;
                            margin:auto;
                            padding:25px;
                            background:#ffffff;'>

                    <h1 style='color:#a77c72;font-family:Georgia,serif;'>
                        HER.
                    </h1>

                    <div style='border-top:1px solid #eadfd9;
                                padding-top:20px;'>

                        <p style='color:#a77c72;
                                  letter-spacing:2px;
                                  font-size:12px;'>
                            NEW ARRIVAL
                        </p>

                        <h2 style='font-family:Georgia,serif;'>
                            Something new has arrived!
                        </h2>

                        <p>
                            We have added a new beauty essential
                            to our collection.
                        </p>

                        <h3>{safeName}</h3>

                        <p style='color:#88766e;'>
                            Category: {safeCategory}
                        </p>

                        <p style='font-size:22px;
                                  font-weight:bold;
                                  color:#493a35;'>
                            Rs. {formattedPrice}
                        </p>

                        <p style='margin:30px 0;'>
                            <a href='{safeUrl}'
                               style='background:#a77c72;
                                      color:white;
                                      padding:14px 28px;
                                      text-decoration:none;
                                      display:inline-block;
                                      letter-spacing:1px;'>
                                SHOP NOW
                            </a>
                        </p>

                        <p style='color:#88766e;'>
                            Thank you for being part of HER.
                        </p>
                    </div>
                </div>";

            return SendEmailAsync(
                recipient,
                $"New arrival at HER. - {productName}",
                html);
        }

        public Task SendOrderDeliveredAsync(
            string recipient,
            string customerName,
            string orderReference,
            string ordersUrl)
        {
            var safeName = WebUtility.HtmlEncode(customerName);
            var safeReference = WebUtility.HtmlEncode(orderReference);
            var safeUrl = WebUtility.HtmlEncode(ordersUrl);

            var html = $@"
                <div style='font-family:Arial,sans-serif;color:#493a35;'>
                    <h1 style='color:#a77c72;'>HER.</h1>
                    <h2>Your order has been delivered!</h2>
                    <p>Hello {safeName},</p>
                    <p>Your order <strong>{safeReference}</strong> has been marked as delivered.</p>
                    <p>We hope you love your new beauty essentials.</p>
                    <p>Please share your experience by rating and reviewing your purchased products.</p>
                    <p>
                        <a href='{safeUrl}'
                           style='background:#a77c72;color:white;padding:12px 22px;text-decoration:none;'>
                           RATE & REVIEW
                        </a>
                    </p>
                    <p>Thank you for shopping with HER.</p>
                </div>";

            return SendEmailAsync(
                recipient,
                $"Your HER. order {orderReference} has been delivered",
                html);
        }

        private async Task SendEmailAsync(
            string recipient,
            string subject,
            string htmlMessage)
        {
            var senderEmail = _configuration["EmailSettings:Email"];
            var appPassword = _configuration["EmailSettings:AppPassword"];

            if (string.IsNullOrWhiteSpace(senderEmail) ||
                string.IsNullOrWhiteSpace(appPassword))
            {
                throw new InvalidOperationException(
                    "Gmail email settings are missing.");
            }

            var message = new MimeMessage();

            message.From.Add(
                new MailboxAddress("HER. Beauty", senderEmail));

            message.To.Add(MailboxAddress.Parse(recipient));
            message.Subject = subject;

            message.Body = new BodyBuilder
            {
                HtmlBody = htmlMessage
            }.ToMessageBody();

            using var client = new SmtpClient();

            await client.ConnectAsync(
                "smtp.gmail.com",
                587,
                SecureSocketOptions.StartTls);

            await client.AuthenticateAsync(
                senderEmail,
                appPassword);

            await client.SendAsync(message);

            await client.DisconnectAsync(true);
        }
    }
}
