using System.Net.Http.Json;
using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NhaXe.Modules.ThongBao.Application;
using NhaXe.Modules.ThongBao.Contracts;
using NhaXe.Modules.ThongBao.Infrastructure;

namespace NhaXe.Tests.ThongBao;

public class DayDienThoaiKhoiDongTests(WebApplicationFactory<Program> f) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Bat_day_thi_API_van_khoi_dong_va_co_tien_trinh_nen()
    {
        var app = f.WithWebHostBuilder(b => { b.UseSetting("environment", "Development"); b.UseSetting("ThongBaoDay:Bat", "true"); });
        var res = await app.CreateClient().GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.IsType<HangDoiDayDienThoai>(app.Services.GetRequiredService<IDayDienThoai>());
        Assert.Contains(app.Services.GetServices<IHostedService>(), h => h is GuiDayDienThoaiNen);
        using var scope = app.Services.CreateScope();
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IThongBaoModule>());
    }

    [Fact]
    public void Mac_dinh_tat_day()
    {
        var app = f.WithWebHostBuilder(b => b.UseSetting("environment", "Development"));
        _ = app.CreateClient();
        Assert.Null(app.Services.GetService<IDayDienThoai>());
    }

    [Fact]
    public async Task Endpoint_ma_day_can_dang_nhap()
    {
        var http = f.WithWebHostBuilder(b => b.UseSetting("environment", "Development")).CreateClient();
        var res = await http.PutAsJsonAsync("/api/auth/ma-day", new { maDay = "ExponentPushToken[x]" });
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }
}
