using Microsoft.EntityFrameworkCore;
using NhaXe.Modules.CongRaVao.Application;

namespace NhaXe.Modules.CongRaVao.Infrastructure;

public sealed class HuanLuyenBienSoRepository(CongRaVaoDbContext db) : IHuanLuyenBienSoRepository
{
    public async Task ThemAsync(MauBienSoHuanLuyen mau, CancellationToken ct)
    {
        db.DuLieuHuanLuyenBienSo.Add(mau);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<MauBienSoHuanLuyen>> LayTatCaAsync(CancellationToken ct) =>
        await db.DuLieuHuanLuyenBienSo.AsNoTracking().OrderBy(x => x.Id).ToListAsync(ct);
}
