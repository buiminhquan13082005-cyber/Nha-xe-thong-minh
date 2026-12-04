using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;
using NhaXe.Modules.TaiKhoan.Application;

namespace NhaXe.Modules.TaiKhoan.Infrastructure;

/// <param name="Host">Máy chủ gửi thư. Docker mặc định "mailpit" (hộp thư giả, xem ở http://localhost:8025); VPS: smtp.gmail.com.</param>
/// <param name="EnableSsl">true với Gmail cổng 587 (STARTTLS).</param>
public record SmtpOptions(string Host, int Port, string From, bool EnableSsl = false, string? User = null, string? Password = null);

/// <summary>Gửi mã khôi phục 6 số qua SMTP. Mã nằm cả ở tiêu đề (thấy ngay trên thông báo điện thoại) và trong thư.</summary>
public sealed class GuiMaKhoiPhucSmtp(SmtpOptions options) : IGuiMaKhoiPhuc
{
    public async Task GuiAsync(string email, string ma, CancellationToken ct)
    {
        using var smtp = new SmtpClient(options.Host, options.Port) { EnableSsl = options.EnableSsl };
        if (!string.IsNullOrWhiteSpace(options.User)) smtp.Credentials = new NetworkCredential(options.User, options.Password);
        using var mail = TaoThu(options.From, email, ma);
        await smtp.SendMailAsync(mail, ct);
    }

    internal static MailMessage TaoThu(string from, string email, string ma)
    {
        var mail = new MailMessage(new MailAddress(from, "Nhà xe thông minh", Encoding.UTF8), new MailAddress(email))
        {
            Subject = $"{ma} là mã đặt lại mật khẩu Nhà xe thông minh",
            SubjectEncoding = Encoding.UTF8,
            BodyEncoding = Encoding.UTF8,
            Body = $"Mã đặt lại mật khẩu của bạn: {ma}\n\n" +
                   "Nhập mã này ở trang Quên mật khẩu cùng mật khẩu mới. Mã có hiệu lực 15 phút, chỉ dùng một lần; " +
                   "nhập sai 5 lần thì mã bị huỷ.\n\n" +
                   "Nếu bạn không yêu cầu đặt lại mật khẩu, hãy bỏ qua email này: mật khẩu của bạn không đổi.",
        };
        var html = $"""
            <div style="font-family:Arial,sans-serif;color:#2c4660;max-width:480px">
              <p>Mã đặt lại mật khẩu Nhà xe thông minh của bạn:</p>
              <p style="font-size:32px;font-weight:bold;letter-spacing:8px;margin:16px 0">{ma}</p>
              <p>Nhập mã này ở trang <b>Quên mật khẩu</b> cùng mật khẩu mới. Mã có hiệu lực <b>15 phút</b>, chỉ dùng một lần;
                 nhập sai 5 lần thì mã bị huỷ.</p>
              <p style="color:#53677a;font-size:13px">Nếu bạn không yêu cầu đặt lại mật khẩu, hãy bỏ qua email này: mật khẩu của bạn không đổi.</p>
            </div>
            """;
        mail.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(html, Encoding.UTF8, MediaTypeNames.Text.Html));
        return mail;
    }
}
