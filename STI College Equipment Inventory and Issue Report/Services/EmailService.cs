using System;
using System.Net;
using System.Net.Mail;
using System.Threading.Tasks;

namespace STI_College_Equipment_Inventory_and_Issue_Report.Services
{
    internal class EmailService
    {
        public async Task SendPasswordResetOTP(
            string recipientEmail,
            string otp)
        {
            string senderEmail =
                Environment.GetEnvironmentVariable("STI_SMTP_EMAIL")
                ?? string.Empty;

            string senderPassword =
                Environment.GetEnvironmentVariable("STI_SMTP_PASSWORD")
                ?? string.Empty;

            if (string.IsNullOrWhiteSpace(senderEmail) ||
                string.IsNullOrWhiteSpace(senderPassword))
            {
                throw new InvalidOperationException(
                    "Email service is not configured."
                );
            }

            using (MailMessage message = new MailMessage())
            {
                message.From = new MailAddress(
                    senderEmail,
                    "STI College Inventory System"
                );

                message.To.Add(recipientEmail);

                message.Subject = "Password Reset Verification Code";

                message.IsBodyHtml = true;

                message.Body = $@"
                    <html>
                    <body style='font-family: Arial, sans-serif;'>
                        <h2>Password Reset Request</h2>

                        <p>
                            We received a request to reset your
                            administrator account password.
                        </p>

                        <p>Your verification code is:</p>

                        <h1 style='letter-spacing: 8px; color: #123B70;'>
                            {otp}
                        </h1>

                        <p>
                            This verification code expires in
                            <strong>10 minutes</strong>.
                        </p>

                        <p>
                            If you did not request a password reset,
                            you can ignore this email.
                        </p>

                        <br/>

                        <p>STI College Equipment Inventory System</p>
                    </body>
                    </html>";

                using (SmtpClient smtp = new SmtpClient(
                    "smtp.gmail.com",
                    587))
                {
                    smtp.Credentials = new NetworkCredential(
                        senderEmail,
                        senderPassword
                    );

                    smtp.EnableSsl = true;

                    await smtp.SendMailAsync(message);
                }
            }
        }
    }
}
