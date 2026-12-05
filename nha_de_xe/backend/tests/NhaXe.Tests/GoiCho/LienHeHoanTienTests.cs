using NhaXe.Modules.GoiCho.Domain;

namespace NhaXe.Tests.GoiCho;

/// <summary>Huỷ gói có tiền hoàn: thông báo cho khách kèm Zalo để nhận tiền; không hoàn thì không kèm.</summary>
public class LienHeHoanTienTests
{
    [Fact]
    public void KhachHuy_CoHoanTien_KemZalo()
    {
        Assert.Equal("Đã huỷ gói 1 tháng của xe 30K66666, hoàn 1.160.000 đ. Liên hệ Zalo số 0987654321 để thanh toán hoàn tiền.",
            NoiDungThongBao.KhachDaHuy("1 tháng", "30K66666", 1160000));
        Assert.DoesNotContain("Zalo", NoiDungThongBao.KhachDaHuy("1 tuần", "29B112345", 0));
    }

    [Fact]
    public void AdminHuy_CoHoanTien_KemZalo()
    {
        Assert.EndsWith("Hoàn 50.000 đ. Liên hệ Zalo số 0987654321 để thanh toán hoàn tiền.",
            NoiDungThongBao.AdminDaHuy("1 tuần", "29B112345", "Vi phạm", 50000));
        Assert.DoesNotContain("Zalo", NoiDungThongBao.AdminDaHuy("1 tuần", "29B112345", "Vi phạm", 0));
    }
}
