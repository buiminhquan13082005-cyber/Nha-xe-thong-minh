using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NhaXe.Modules.CongRaVao.Application;
using NhaXe.SharedKernel;

namespace NhaXe.Modules.CongRaVao.Infrastructure;

public sealed class BaoMatXeRepository(CongRaVaoDbContext db) : IBaoMatXeRepository
{
    public Task<bool> CoBaoCaoChoXuLyAsync(int luotGuiId, CancellationToken ct) =>
        db.BaoCaoMatXe.AnyAsync(x => x.LuotGuiId == luotGuiId && x.TrangThai == TrangThaiBaoMat.ChoXuLy, ct);

    public async Task<IReadOnlyList<int>> LayLuotDangBaoAsync(IReadOnlyCollection<int> luotGuiIds, CancellationToken ct) =>
        luotGuiIds.Count == 0 ? Array.Empty<int>()
            : await db.BaoCaoMatXe.Where(x => luotGuiIds.Contains(x.LuotGuiId) && x.TrangThai == TrangThaiBaoMat.ChoXuLy)
                .Select(x => x.LuotGuiId).Distinct().ToListAsync(ct);

    public Task<int> DemCuaTaiKhoanTuLucAsync(int taiKhoanId, DateTime tuLuc, CancellationToken ct) =>
        db.BaoCaoMatXe.CountAsync(x => x.TaiKhoanId == taiKhoanId && x.TaoLuc >= tuLuc, ct);

    public Task<int> DemChoXuLyAsync(CancellationToken ct) =>
        db.BaoCaoMatXe.CountAsync(x => x.TrangThai == TrangThaiBaoMat.ChoXuLy, ct);

    public Task<BaoMatXe?> TimAsync(int id, CancellationToken ct) => db.BaoCaoMatXe.FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task<IReadOnlyList<BaoMatXe>> LayDanhSachAsync(string? trangThai, int soDong, CancellationToken ct) =>
        await db.BaoCaoMatXe.AsNoTracking()
            .Where(x => trangThai == null || x.TrangThai == trangThai)
            .OrderByDescending(x => x.TaoLuc).ThenByDescending(x => x.Id)
            .Take(soDong)
            .ToListAsync(ct);

    public void Them(BaoMatXe baoCao) => db.BaoCaoMatXe.Add(baoCao);

    public async Task LuuAsync(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            // Hai lần bấm gần như cùng lúc: chỉ mục UX_bao_mat_xe_luot_cho_xu_ly (V023) chặn báo cáo thứ hai của cùng lượt
            throw BaoMatXeUseCase.LoiDaBao();
        }
    }
}
