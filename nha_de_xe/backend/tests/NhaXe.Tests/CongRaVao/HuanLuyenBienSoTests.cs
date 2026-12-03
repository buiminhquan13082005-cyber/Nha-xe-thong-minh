using NhaXe.Modules.CongRaVao.Application;
using NhaXe.SharedKernel;

namespace NhaXe.Tests.CongRaVao;

public class FakeKhoAnhCongHuanLuyen : IKhoAnhCong
{
    public byte[]? DaLuu { get; private set; }
    public string? ContentType { get; private set; }
    public Task<string> LuuAsync(byte[] anh, string loaiAnh, DateTime luc, CancellationToken ct)
    { DaLuu = anh; ContentType = loaiAnh; return Task.FromResult("cong/20261203/0123456789abcdef0123456789abcdef.jpg"); }
    public Task<Stream?> MoAsync(string khoa, CancellationToken ct) => Task.FromResult<Stream?>(DaLuu is null ? null : new MemoryStream(DaLuu));
}

public class FakeHuanLuyenBienSoRepository : IHuanLuyenBienSoRepository
{
    public List<MauBienSoHuanLuyen> Mau { get; } = [];
    public Task ThemAsync(MauBienSoHuanLuyen mau, CancellationToken ct) { mau.Id = Mau.Count + 1; Mau.Add(mau); return Task.CompletedTask; }
    public Task<IReadOnlyList<MauBienSoHuanLuyen>> LayTatCaAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<MauBienSoHuanLuyen>>(Mau);
}

public class HuanLuyenBienSoTests
{
    private static readonly byte[] AnhJpeg = [255, 216, 255, 0];

    [Fact]
    public async Task LuuCapBienAIvaBienDung_KemAnhVaDoTinCay()
    {
        var repo = new FakeHuanLuyenBienSoRepository();
        var kho = new FakeKhoAnhCongHuanLuyen();
        var clock = new FakeClock();
        await new LuuDuLieuHuanLuyenBienSoUseCase(repo, kho, clock).ThucHienAsync(
            7, "30a-123.45", 0.73m, "51g-678.90", AnhJpeg, "image/jpeg", 123, "VAO");

        var mau = Assert.Single(repo.Mau);
        Assert.Equal("30A12345", mau.BienSoAiDoc);
        Assert.Equal("51G67890", mau.BienSoDung);
        Assert.Equal(0.73m, mau.DoTinCay);
        Assert.Equal(7, mau.AdminId);
        Assert.Equal(123, mau.LuotGuiId);
        Assert.Equal("VAO", mau.Cong);
        Assert.Equal(AnhJpeg, kho.DaLuu);
    }

    [Fact]
    public async Task KhongLuuNeuBienAIvaBienAdminGiongNhau()
    {
        var uc = new LuuDuLieuHuanLuyenBienSoUseCase(new FakeHuanLuyenBienSoRepository(), new FakeKhoAnhCongHuanLuyen(), new FakeClock());
        var loi = await Assert.ThrowsAsync<LoiNghiepVu>(() => uc.ThucHienAsync(7, "30A12345", 0.9m, "30a-123.45", AnhJpeg, "image/jpeg", 1, "VAO"));
        Assert.Equal("BIEN_SO_KHONG_THAY_DOI", loi.Ma);
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(1.01)]
    public async Task DoTinCayNgoaiKhoang_BiChan(double diem)
    {
        var uc = new LuuDuLieuHuanLuyenBienSoUseCase(new FakeHuanLuyenBienSoRepository(), new FakeKhoAnhCongHuanLuyen(), new FakeClock());
        var loi = await Assert.ThrowsAsync<LoiNghiepVu>(() => uc.ThucHienAsync(7, "30A12345", (decimal)diem, "51G67890", AnhJpeg, "image/jpeg", 1, "VAO"));
        Assert.Equal("DO_TIN_CAY_SAI", loi.Ma);
    }

    [Fact]
    public async Task AnhSaiDinhDang_BiChan()
    {
        var uc = new LuuDuLieuHuanLuyenBienSoUseCase(new FakeHuanLuyenBienSoRepository(), new FakeKhoAnhCongHuanLuyen(), new FakeClock());
        var loi = await Assert.ThrowsAsync<LoiNghiepVu>(() => uc.ThucHienAsync(7, "30A12345", 0.9m, "51G67890", AnhJpeg, "image/png", 1, "VAO"));
        Assert.Equal("ANH_HUAN_LUYEN_SAI_DINH_DANG", loi.Ma);
    }
}
