using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using NhaXe.Modules.TaiKhoan.Application;
using TK = NhaXe.Modules.TaiKhoan.Domain.TaiKhoan;

namespace NhaXe.Modules.TaiKhoan.Infrastructure;

public record JwtOptions(string Key, string Issuer, int SoGioHetHan);

public class JwtTokenService : ITokenService
{
    public const string ClaimPhien = "phien";
    /// <summary>Có claim này (= "1"): đăng nhập bằng mật khẩu tạm, API chỉ cho đổi mật khẩu / xem tài khoản / đăng xuất.</summary>
    public const string ClaimPhaiDoiMatKhau = "pdmk";
    private readonly JwtOptions _opt;
    public JwtTokenService(JwtOptions opt) => _opt = opt;

    public string TaoToken(TK tk, string phien)
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, tk.Id.ToString()),
            new("name", tk.HoTen),
            new("role", tk.VaiTro),
            new(ClaimPhien, phien)
        };
        if (tk.PhaiDoiMatKhau) claims.Add(new Claim(ClaimPhaiDoiMatKhau, "1"));
        var creds = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_opt.Key)), SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(_opt.Issuer, _opt.Issuer, claims, expires: DateTime.UtcNow.AddHours(_opt.SoGioHetHan), signingCredentials: creds);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
