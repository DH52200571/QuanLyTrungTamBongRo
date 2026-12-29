using System.Net;
using Microsoft.EntityFrameworkCore;
using NguyenNgoKhanhDuy_DH52200571.Data;
using NguyenNgoKhanhDuy_DH52200571.Models;
using NguyenNgoKhanhDuy_DH52200571.Models.Entities;

namespace NguyenNgoKhanhDuy_DH52200571.Services;

// FR-10: gửi email nhắc lịch cho phụ huynh về các ca học bắt đầu trong 24 giờ tới.
// Mỗi (ca học, địa chỉ email) chỉ nhắc một lần, tra theo bảng nhật ký.
public class NhacLichService
{
    public const string DoiTuongNhatKy = "NhacLich";
    private readonly BongRoContext _db;
    private readonly IEmailService _email;

    public NhacLichService(BongRoContext db, IEmailService email)
    {
        _db = db;
        _email = email;
    }

    // Trả về số email đã gửi thành công
    public async Task<int> GuiAsync(DateTime bayGio, int? nguoiThaoTacId = null, CancellationToken ct = default)
    {
        var den = bayGio.AddHours(24);
        var cas = await _db.CaHocs
            .Include(c => c.LopHoc)
            .Include(c => c.San)
            .Where(c => c.TrangThai != TrangThaiCa.DaHuy && c.GioBatDau > bayGio && c.GioBatDau <= den)
            .ToListAsync(ct);
        if (cas.Count == 0) return 0;

        var adminId = nguoiThaoTacId ?? await _db.NguoiDungs
            .Where(n => n.VaiTro == VaiTros.Admin)
            .Select(n => (int?)n.Id)
            .FirstOrDefaultAsync(ct);

        var soGui = 0;
        foreach (var ca in cas)
        {
            var nguoiNhan = await _db.DangKyLops
                .Where(d => d.LopHocId == ca.LopHocId && d.TrangThai == TrangThaiDangKy.DaKichHoat)
                .Select(d => new { Email = d.HocVien.PhuHuynh.NguoiDung.Email, d.HocVien.HoTen })
                .ToListAsync(ct);

            foreach (var nhom in nguoiNhan
                         .Where(x => !string.IsNullOrWhiteSpace(x.Email))
                         .GroupBy(x => x.Email!.Trim(), StringComparer.OrdinalIgnoreCase))
            {
                var email = nhom.Key;
                var daNhac = await _db.NhatKys.AnyAsync(n =>
                    n.DoiTuong == DoiTuongNhatKy && n.DoiTuongId == ca.Id && n.GiaTriMoi == email, ct);
                if (daNhac) continue;

                var tenHocVien = string.Join(", ", nhom.Select(x => WebUtility.HtmlEncode(x.HoTen)));
                var noiDung =
                    $"<h2>Nhắc lịch học bóng rổ</h2>" +
                    $"<p>Học viên: <b>{tenHocVien}</b></p>" +
                    $"<p>Lớp: <b>{WebUtility.HtmlEncode(ca.LopHoc?.Ten ?? "")}</b></p>" +
                    $"<p>Thời gian: <b>{ca.GioBatDau:dd/MM/yyyy HH:mm} – {ca.GioKetThuc:HH:mm}</b></p>" +
                    $"<p>Địa điểm: <b>{WebUtility.HtmlEncode(ca.San?.Ten ?? "")}</b></p>";

                try
                {
                    await _email.SendAsync(email, "Nhắc lịch học bóng rổ", noiDung, ct);
                }
                catch
                {
                    continue;   // lỗi SMTP của một người nhận không chặn những người còn lại
                }

                soGui++;
                if (adminId.HasValue)
                {
                    _db.NhatKys.Add(new NhatKy
                    {
                        NguoiThaoTacId = adminId.Value,
                        ThoiGian = DateTime.Now,
                        DoiTuong = DoiTuongNhatKy,
                        DoiTuongId = ca.Id,
                        GiaTriCu = "",
                        GiaTriMoi = email
                    });
                    await _db.SaveChangesAsync(ct);
                }
            }
        }
        return soGui;
    }
}

// Chạy nền: mỗi giờ gọi NhacLichService một lần
public class NhacLichHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<NhacLichHostedService> _logger;

    public NhacLichHostedService(IServiceScopeFactory scopeFactory, ILogger<NhacLichHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try { await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken); }
        catch (OperationCanceledException) { return; }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var dichVu = scope.ServiceProvider.GetRequiredService<NhacLichService>();
                var so = await dichVu.GuiAsync(DateTime.Now, null, stoppingToken);
                if (so > 0) _logger.LogInformation("Đã gửi {So} email nhắc lịch học.", so);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Không chạy được tác vụ nhắc lịch.");
            }

            try { await Task.Delay(TimeSpan.FromHours(1), stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }
}