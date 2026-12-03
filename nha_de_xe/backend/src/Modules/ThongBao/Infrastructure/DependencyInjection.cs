using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NhaXe.Modules.ThongBao.Application;

namespace NhaXe.Modules.ThongBao.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddThongBaoModule(this IServiceCollection s, string connectionString, ThongBaoDayOptions? day = null)
    {
        s.AddDbContext<ThongBaoDbContext>(o => o.UseSqlServer(connectionString));
        s.AddScoped<IThongBaoStore, ThongBaoStore>();
        s.AddThongBaoApplication();
        if (day is { Bat: true })
        {
            // Thông báo đẩy điện thoại (Expo Push). Tắt thì ThongBaoModule nhận IDayDienThoai = null, chạy như cũ.
            s.AddSingleton(day);
            s.AddSingleton<HangDoiDayDienThoai>();
            s.AddSingleton<IDayDienThoai>(sp => sp.GetRequiredService<HangDoiDayDienThoai>());
            s.AddSingleton<IExpoPushClient>(_ => new ExpoPushClient(new HttpClient(new SocketsHttpHandler
                { PooledConnectionLifetime = TimeSpan.FromMinutes(5) }) { Timeout = TimeSpan.FromSeconds(10) }, day));
            s.AddScoped<GuiLoDayDienThoai>();
            s.AddHostedService<GuiDayDienThoaiNen>();
        }
        return s;
    }
}
