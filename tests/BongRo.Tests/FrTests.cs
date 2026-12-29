using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NguyenNgoKhanhDuy_DH52200571.Controllers;
using NguyenNgoKhanhDuy_DH52200571.Data;
using NguyenNgoKhanhDuy_DH52200571.Models;
using NguyenNgoKhanhDuy_DH52200571.Models.Entities;
using NguyenNgoKhanhDuy_DH52200571.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Xunit;
using static BongRo.Tests.H;
using DiemDanhEntity = NguyenNgoKhanhDuy_DH52200571.Models.Entities.DiemDanh;

namespace BongRo.Tests;

// Mã TC dùng chung với evidence/KET_QUA_KIEM_THU.csv
public class FrTests
{
    // ---------- FR-01: đăng nhập theo vai trò ----------
    [Theory]
    [InlineData(VaiTros.Admin, "Index", "Admin")]
    [InlineData(VaiTros.Hlv, "Index", "Coach")]
    [InlineData(VaiTros.PhuHuynh, "Index", "PhuHuynh")]
    public async Task FR01_DangNhapDungVaiTro_ChuyenDungTrang(string vaiTro, string action, string controller)
    {
        using var db = H.NewDb();
        H.User(db, "user1", vaiTro, "MatKhau@123");
        var s = new FakeSession();
        var c = H.Setup(new DangNhapController(db), s);
        var r = Assert.IsType<RedirectToActionResult>(await c.Login("user1", "MatKhau@123"));
        Assert.Equal(action, r.ActionName);
        Assert.Equal(controller, r.ControllerName);
        Assert.Equal(vaiTro, s.GetString("VaiTro"));
    }

    [Fact]
    public async Task TC_FR01_04_SaiMatKhau_KhongDangNhap()
    {
        using var db = H.NewDb();
        H.User(db, "user1", VaiTros.Admin, "MatKhau@123");
        var s = new FakeSession();
        var c = H.Setup(new DangNhapController(db), s);
        Assert.IsType<ViewResult>(await c.Login("user1", "sai"));
        Assert.Null(s.GetString("VaiTro"));
    }

    [Fact]
    public async Task TC_NFR01_02_Sai5Lan_BiKhoaTam()
    {
        using var db = H.NewDb();
        H.User(db, "user1", VaiTros.Admin, "MatKhau@123");
        var c = H.Setup(new DangNhapController(db));
        for (int i = 0; i < 5; i++) await c.Login("user1", "sai");
        Assert.NotNull(db.NguoiDungs.Single().KhoaDen);
        var s = new FakeSession();
        var c2 = H.Setup(new DangNhapController(db), s);
        Assert.IsType<ViewResult>(await c2.Login("user1", "MatKhau@123")); // đúng mật khẩu nhưng đang bị khóa
        Assert.Null(s.GetString("VaiTro"));
    }

    // ---------- FR-02 (đồng ý phụ huynh) và FR-03 (lớp, sĩ số) ----------
    [Fact]
    public async Task TC_FR03_02_GhiDanhHopLe_TaoDangKyChoDuyet()
    {
        using var db = H.NewDb();
        var lop = H.Lop(db, H.Hlv(db, "h1"), 2);
        var hv = H.HocVien(db, 12, true);
        var c = H.Setup(new AdminController(db, new FakeEmail()));
        await c.GhiDanh(hv.Id, lop.Id);
        Assert.Equal(TrangThaiDangKy.ChoDuyet, db.DangKyLops.Single().TrangThai);
    }

    [Fact]
    public async Task TC_FR03_01_LopDaDuSiSo_BiTuChoi()
    {
        using var db = H.NewDb();
        var lop = H.Lop(db, H.Hlv(db, "h1"), 1);
        var hv1 = H.HocVien(db, 12, true);
        var hv2 = H.HocVien(db, 12, true);
        db.DangKyLops.Add(new DangKyLop { HocVienId = hv1.Id, LopHocId = lop.Id, TrangThai = TrangThaiDangKy.DaKichHoat });
        db.SaveChanges();
        var c = H.Setup(new AdminController(db, new FakeEmail()));
        await c.GhiDanh(hv2.Id, lop.Id);
        Assert.Equal(1, db.DangKyLops.Count());
        Assert.Contains("sĩ số", H.Loi(c));
    }

    [Fact]
    public async Task TC_FR02_01_DuoiTuoiChuaCoDongYPhuHuynh_BiTuChoi()
    {
        using var db = H.NewDb();
        var lop = H.Lop(db, H.Hlv(db, "h1"), 5);
        var hv = H.HocVien(db, 10, false);
        var c = H.Setup(new AdminController(db, new FakeEmail()));
        await c.GhiDanh(hv.Id, lop.Id);
        Assert.Empty(db.DangKyLops);
        Assert.Contains("phụ huynh", H.Loi(c));
    }

    [Fact]
    public async Task TC_FR03_03_GhiDanhTrungLop_BiTuChoi()
    {
        using var db = H.NewDb();
        var lop = H.Lop(db, H.Hlv(db, "h1"), 5);
        var hv = H.HocVien(db, 12, true);
        var c = H.Setup(new AdminController(db, new FakeEmail()));
        await c.GhiDanh(hv.Id, lop.Id);
        await c.GhiDanh(hv.Id, lop.Id);
        Assert.Equal(1, db.DangKyLops.Count());
    }

    // ---------- FR-04: lịch không trùng (sân) ----------
    private static (BongRoContext db, AdminController c, LopHoc lop, San san, HuanLuyenVien h1, HuanLuyenVien h2) CaSetup()
    {
        var db = H.NewDb();
        var h1 = H.Hlv(db, "h1");
        var h2 = H.Hlv(db, "h2");
        var lop = H.Lop(db, h1, 10);
        var san = new San { Ten = "San 1", DiaChi = "x" };
        db.Sans.Add(san);
        db.SaveChanges();
        return (db, H.Setup(new AdminController(db, new FakeEmail())), lop, san, h1, h2);
    }

    private static TaoCaHocInputVM Ca(LopHoc l, San s, HuanLuyenVien h, int gio, int phut = 60) => new()
    {
        LopHocId = l.Id,
        SanId = s.Id,
        HlvId = h.Id,
        GioBatDau = DateTime.Today.AddDays(1).AddHours(gio),
        GioKetThuc = DateTime.Today.AddDays(1).AddHours(gio).AddMinutes(phut)
    };

    [Fact]
    public async Task TC_FR04_03_CungSanKhacGio_ChoPhep()
    {
        var (db, c, lop, san, h1, h2) = CaSetup();
        using var _ = db;
        await c.TaoCaHoc(Ca(lop, san, h1, 8));
        await c.TaoCaHoc(Ca(lop, san, h2, 10));
        Assert.Equal(2, db.CaHocs.Count());
    }

    [Fact]
    public async Task TC_FR04_01_CungSanGioChongNhau_BiChan()
    {
        var (db, c, lop, san, h1, h2) = CaSetup();
        using var _ = db;

        await c.TaoCaHoc(Ca(lop, san, h1, 8));
        await c.TaoCaHoc(Ca(lop, san, h2, 8, 30));

        Assert.Equal(1, db.CaHocs.Count());
        Assert.Contains("đã có ca học khác", H.Loi(c));
    }

    // ---------- FR-04: lịch không trùng (HLV, trợ giảng) ----------
    [Fact]
    public async Task TC_FR04_02_CungHlvKhacSanGioChongNhau_BiChan()
    {
        var (db, c, lop, san, h1, _) = CaSetup();
        using var _d = db;
        var san2 = new San { Ten = "San 2", DiaChi = "x" };
        db.Sans.Add(san2);
        db.SaveChanges();
        await c.TaoCaHoc(Ca(lop, san, h1, 8));
        await c.TaoCaHoc(Ca(lop, san2, h1, 8, 30));
        Assert.Equal(1, db.CaHocs.Count());
        Assert.Contains("HLV", H.Loi(c));
    }

    [Fact]
    public async Task TC_FR04_04_HlvChinhVaTroGiangLaMotNguoi_BiChan()
    {
        var (db, c, lop, san, h1, _) = CaSetup();
        using var _d = db;
        var input = Ca(lop, san, h1, 8);
        input.TroGiangId = h1.Id;
        await c.TaoCaHoc(input);
        Assert.Empty(db.CaHocs);
    }

    [Fact]
    public async Task TC_FR04_05_CaDaHuy_KhongGayTrung()
    {
        var (db, c, lop, san, h1, _) = CaSetup();
        using var _d = db;
        await c.TaoCaHoc(Ca(lop, san, h1, 8));
        db.CaHocs.Single().TrangThai = TrangThaiCa.DaHuy;
        db.SaveChanges();
        await c.TaoCaHoc(Ca(lop, san, h1, 8));
        Assert.Equal(2, db.CaHocs.Count());
    }

    // ---------- FR-07 & NFR-05: form đăng ký học thử ----------
    [Fact]
    public async Task TC_FR07_01_DangKyHocThuHopLe_TaoYeuCauChoXuLy()
    {
        using var db = H.NewDb();
        var c = H.Setup(new DangKyHocThuController(db));
        c.HttpContext.Connection.RemoteIpAddress = IPAddress.Parse("192.168.10.1");

        var input = new DangKyHocThu
        {
            HoTen = "Nguyen Minh Khang",
            SoDienThoai = "0901234567",
            NgaySinh = DateTime.Today.AddYears(-11),
            GhiChu = "Muốn học thử cuối tuần"
        };

        var result = Assert.IsType<RedirectToActionResult>(await c.Gui(input));
        Assert.Equal("Index", result.ActionName);
        Assert.Equal("Home", result.ControllerName);

        var banGhi = Assert.Single(db.DangKyHocThus);
        Assert.Equal("Nguyen Minh Khang", banGhi.HoTen);
        Assert.Equal("0901234567", banGhi.SoDienThoai);
        Assert.Equal("Chờ xử lý", banGhi.TrangThai);
        Assert.Equal("Đăng ký học thử thành công! Trung tâm sẽ liên hệ với bạn.", c.TempData["ThongBaoDangKy"]);
    }

    [Fact]
    public async Task TC_FR07_02_DangKyHocThuThieuThongTin_BiTuChoi()
    {
        using var db = H.NewDb();
        var c = H.Setup(new DangKyHocThuController(db));
        c.HttpContext.Connection.RemoteIpAddress = IPAddress.Parse("192.168.10.2");

        var result = Assert.IsType<RedirectToActionResult>(await c.Gui(new DangKyHocThu { HoTen = "", SoDienThoai = "" }));
        Assert.Equal("Index", result.ActionName);
        Assert.Equal("Home", result.ControllerName);
        Assert.Empty(db.DangKyHocThus);
        Assert.Equal("Vui lòng nhập họ tên và số điện thoại.", c.TempData["LoiDangKy"]);
    }

    [Fact]
    public async Task TC_FR07_03_SoDienThoaiSaiDinhDang_BiTuChoi()
    {
        using var db = H.NewDb();
        var c = H.Setup(new DangKyHocThuController(db));
        c.HttpContext.Connection.RemoteIpAddress = IPAddress.Parse("192.168.10.3");

        await c.Gui(new DangKyHocThu { HoTen = "Tran Van Binh", SoDienThoai = "12345" });
        Assert.Empty(db.DangKyHocThus);
        Assert.Equal("Số điện thoại gồm 10 chữ số và bắt đầu bằng 0.", c.TempData["LoiDangKy"]);
    }

    [Fact]
    public async Task TC_FR07_04_LopHocKhongTonTai_BiTuChoi()
    {
        using var db = H.NewDb();
        var c = H.Setup(new DangKyHocThuController(db));
        c.HttpContext.Connection.RemoteIpAddress = IPAddress.Parse("192.168.10.4");

        await c.Gui(new DangKyHocThu { HoTen = "Le Thi Mai", SoDienThoai = "0912345678", LopHocId = 999999 });
        Assert.Empty(db.DangKyHocThus);
        Assert.Equal("Lớp học không tồn tại.", c.TempData["LoiDangKy"]);
    }

    [Fact]
    public async Task TC_NFR05_01_GuiQua3LanTrong10Phut_BiChan()
    {
        using var db = H.NewDb();
        var c = H.Setup(new DangKyHocThuController(db));
        c.HttpContext.Connection.RemoteIpAddress = IPAddress.Parse("192.168.10.99");

        for (int i = 0; i < 4; i++)
        {
            await c.Gui(new DangKyHocThu { HoTen = $"Hoc Vien {i}", SoDienThoai = "0909999999" });
        }

        Assert.Equal(3, db.DangKyHocThus.Count());
        Assert.Equal("Bạn đã gửi quá nhiều lần. Vui lòng thử lại sau ít phút.", c.TempData["LoiDangKy"]);
    }

    // FR-05: điểm danh (gọi CoachController thật)
    private record CanhDiemDanh(BongRoContext Db, HuanLuyenVien Hlv, LopHoc Lop, CaHoc Ca, HocVien Hv);

    // Một lớp, một ca đang trong khung giờ điểm danh, một học viên đã kích hoạt có học phí còn 10 buổi
    private static CanhDiemDanh DungCanhDiemDanh()
    {
        var db = H.NewDb();
        var hlv = H.Hlv(db, "hlv_" + Guid.NewGuid().ToString("N")[..5]);
        var lop = H.Lop(db, hlv, 10);
        var san = new San { Ten = "San A", DiaChi = "Trung tam" };
        db.Sans.Add(san);
        db.SaveChanges();

        var ca = new CaHoc
        {
            LopHocId = lop.Id,
            SanId = san.Id,
            HlvId = hlv.Id,
            GioBatDau = DateTime.Now.AddHours(-1),
            GioKetThuc = DateTime.Now.AddHours(1)
        };
        db.CaHocs.Add(ca);

        var hv = H.HocVien(db, 10, true);
        db.DangKyLops.Add(new DangKyLop { HocVienId = hv.Id, LopHocId = lop.Id, TrangThai = TrangThaiDangKy.DaKichHoat });
        db.HocPhis.Add(new HocPhi
        {
            HocVienId = hv.Id,
            LopHocId = lop.Id,
            TongSoBuoi = 10,
            SoBuoiConLai = 10,
            TrangThai = TrangThaiHocPhi.DangHieuLuc
        });
        db.SaveChanges();
        return new CanhDiemDanh(db, hlv, lop, ca, hv);
    }

    private static CoachController CoachCua(BongRoContext db, HuanLuyenVien hlv)
    {
        var s = new FakeSession();
        s.SetInt32("UserId", hlv.NguoiDungId);
        return H.Setup(new CoachController(db), s);
    }

    private static DiemDanhPageVM PhieuDiemDanh(int caId, int hocVienId, string trangThai, string? muc = null, string? nhanXet = null) =>
        new()
        {
            Ca = new CaHienTaiVM { CaId = caId },
            HocViens = new List<DiemDanhItemVM>
            {
                new() { Id = hocVienId, TrangThai = trangThai, MucDanhGia = muc, NhanXet = nhanXet }
            }
        };

    [Fact]
    public async Task TC_FR05_02_LuuDiemDanhCoMat_GhiDiemDanhVaTruMotBuoi()
    {
        var x = DungCanhDiemDanh();
        var c = CoachCua(x.Db, x.Hlv);

        await c.LuuDiemDanh(PhieuDiemDanh(x.Ca.Id, x.Hv.Id, TrangThaiDiemDanh.CoMat, MucDanhGia.Dat, "Tot"));

        var dd = Assert.Single(x.Db.DiemDanhs);
        Assert.Equal(TrangThaiDiemDanh.CoMat, dd.TrangThai);
        Assert.Equal(MucDanhGia.Dat, dd.MucDanhGia);
        Assert.Equal("Tot", dd.NhanXet);
        Assert.Equal(9, x.Db.HocPhis.Single().SoBuoiConLai);
    }

    [Fact]
    public async Task TC_FR05_03_VangCoPhep_KhongTruBuoi()
    {
        var x = DungCanhDiemDanh();
        var c = CoachCua(x.Db, x.Hlv);

        await c.LuuDiemDanh(PhieuDiemDanh(x.Ca.Id, x.Hv.Id, TrangThaiDiemDanh.VangCoPhep));

        Assert.Equal(TrangThaiDiemDanh.VangCoPhep, Assert.Single(x.Db.DiemDanhs).TrangThai);
        Assert.Equal(10, x.Db.HocPhis.Single().SoBuoiConLai);
    }

    [Fact]
    public async Task TC_FR05_04_LuuHaiLan_CapNhatKhongTaoTrung()
    {
        var x = DungCanhDiemDanh();
        var c = CoachCua(x.Db, x.Hlv);

        await c.LuuDiemDanh(PhieuDiemDanh(x.Ca.Id, x.Hv.Id, TrangThaiDiemDanh.CoMat));
        await c.LuuDiemDanh(PhieuDiemDanh(x.Ca.Id, x.Hv.Id, TrangThaiDiemDanh.VangKhongPhep));

        var dd = Assert.Single(x.Db.DiemDanhs);
        Assert.Equal(TrangThaiDiemDanh.VangKhongPhep, dd.TrangThai);
    }

    [Fact]
    public async Task TC_FR05_05_HlvKhacLop_BiTuChoiKhongGhiDiemDanh()
    {
        var x = DungCanhDiemDanh();
        var hlvKhac = H.Hlv(x.Db, "hlv_khac");
        var c = CoachCua(x.Db, hlvKhac);

        var r = await c.LuuDiemDanh(PhieuDiemDanh(x.Ca.Id, x.Hv.Id, TrangThaiDiemDanh.CoMat));

        var sc = Assert.IsAssignableFrom<StatusCodeResult>(r);
        Assert.Equal(403, sc.StatusCode);
        Assert.Empty(x.Db.DiemDanhs);
    }

    [Fact]
    public async Task TC_FR05_06_CaQua24Gio_BiKhoa()
    {
        var x = DungCanhDiemDanh();
        x.Ca.GioBatDau = DateTime.Now.AddHours(-31);
        x.Ca.GioKetThuc = DateTime.Now.AddHours(-30);
        x.Db.SaveChanges();
        var c = CoachCua(x.Db, x.Hlv);

        await c.LuuDiemDanh(PhieuDiemDanh(x.Ca.Id, x.Hv.Id, TrangThaiDiemDanh.CoMat));

        Assert.NotNull(H.Loi(c));
        Assert.Empty(x.Db.DiemDanhs);
    }

    [Fact]
    public async Task TC_FR05_07_HocVienKhongThuocLop_BiBoQua()
    {
        var x = DungCanhDiemDanh();
        var nguoiLa = H.HocVien(x.Db, 10, true);   // chưa đăng ký lớp nào
        var c = CoachCua(x.Db, x.Hlv);

        await c.LuuDiemDanh(PhieuDiemDanh(x.Ca.Id, nguoiLa.Id, TrangThaiDiemDanh.CoMat));

        Assert.Empty(x.Db.DiemDanhs);
    }

    
    // FR-06: học phí và công nợ (gọi AdminController thật)
    private static AdminController AdminCua(BongRoContext db) =>
        H.Setup(new AdminController(db, new FakeEmail()));

    private static async Task<BaoCaoVM> LayBaoCao(AdminController c, int? thang = null, int? nam = null)
    {
        var v = Assert.IsType<ViewResult>(await c.BaoCao(thang, nam));
        return Assert.IsType<BaoCaoVM>(v.Model);
    }

    // Một học viên, một học phí; trả về học phí để gắn hóa đơn
    private static (BongRoContext Db, LopHoc Lop, HocVien Hv, HocPhi Hp) DungCanhHocPhi()
    {
        var db = H.NewDb();
        var hlv = H.Hlv(db, "hlv_" + Guid.NewGuid().ToString("N")[..5]);
        var lop = H.Lop(db, hlv, 10);
        var hv = H.HocVien(db, 10, true);
        var hp = new HocPhi
        {
            HocVienId = hv.Id,
            LopHocId = lop.Id,
            TongSoBuoi = 10,
            SoBuoiConLai = 10,
            TrangThai = TrangThaiHocPhi.ChoThanhToan
        };
        db.HocPhis.Add(hp);
        db.SaveChanges();
        return (db, lop, hv, hp);
    }

    [Fact]
    public async Task TC_FR06_02_CongNoKhopTinhTay_SauKhiXacNhanKhoanThu()
    {
        var (db, _, _, hp) = DungCanhHocPhi();
        db.HoaDons.Add(new HoaDon { HocPhiId = hp.Id, MaHoaDon = "HD0001", SoTien = 1_000_000m, TrangThai = TrangThaiHoaDon.DaThanhToan, NgayDong = DateTime.Now });
        var hd2 = new HoaDon { HocPhiId = hp.Id, MaHoaDon = "HD0002", SoTien = 500_000m, TrangThai = TrangThaiHoaDon.ChoXacNhan };
        db.HoaDons.Add(hd2);
        db.SaveChanges();
        var c = AdminCua(db);

        // Tính tay: phải thu 1.500.000, đã thu 1.000.000, còn nợ 500.000
        var truoc = await LayBaoCao(c);
        var no = Assert.Single(truoc.CongNoTheoHocVien);
        Assert.Equal(1_500_000m, no.PhaiThu);
        Assert.Equal(1_000_000m, no.DaThu);

        await c.XacNhanHoaDon(hd2.Id);

        // Sau khi ghi khoản thu 500.000: hết nợ, tổng đã thu 1.500.000
        var sau = await LayBaoCao(c);
        Assert.Empty(sau.CongNoTheoHocVien);
        Assert.Equal(1_500_000m, sau.TongDaThu);
        Assert.Equal(1_500_000m, sau.TongPhaiThu);
    }

    [Fact]
    public async Task TC_FR06_03_XacNhanHoaDon_KichHoatDangKyVaHocPhi()
    {
        var (db, lop, hv, hp) = DungCanhHocPhi();
        db.DangKyLops.Add(new DangKyLop { HocVienId = hv.Id, LopHocId = lop.Id, TrangThai = TrangThaiDangKy.ChoHocPhi });
        var hd = new HoaDon { HocPhiId = hp.Id, MaHoaDon = "HD0001", SoTien = 1_000_000m, TrangThai = TrangThaiHoaDon.ChoXacNhan };
        db.HoaDons.Add(hd);
        db.SaveChanges();
        var c = AdminCua(db);

        await c.XacNhanHoaDon(hd.Id);

        Assert.Equal(TrangThaiHoaDon.DaThanhToan, db.HoaDons.Single().TrangThai);
        Assert.Equal(TrangThaiHocPhi.DangHieuLuc, db.HocPhis.Single().TrangThai);
        Assert.Equal(TrangThaiDangKy.DaKichHoat, db.DangKyLops.Single().TrangThai);
    }

    [Fact]
    public async Task TC_FR06_04_XacNhanHaiLan_LanHaiBiTuChoi()
    {
        var (db, _, _, hp) = DungCanhHocPhi();
        var hd = new HoaDon { HocPhiId = hp.Id, MaHoaDon = "HD0001", SoTien = 1_000_000m, TrangThai = TrangThaiHoaDon.ChoXacNhan };
        db.HoaDons.Add(hd);
        db.SaveChanges();
        var c = AdminCua(db);

        await c.XacNhanHoaDon(hd.Id);
        await c.XacNhanHoaDon(hd.Id);

        Assert.NotNull(H.Loi(c));
        Assert.Equal(1_000_000m, (await LayBaoCao(c)).TongDaThu);   // không bị tính hai lần
    }

    // FR-09: báo cáo (gọi AdminController.BaoCao thật)
    [Fact]
    public async Task TC_FR09_02_SiSoTheoLop_ChiTinhHocVienDaKichHoat()
    {
        var db = H.NewDb();
        var hlv = H.Hlv(db, "hlv_bc2");
        var lop = H.Lop(db, hlv, 15);
        var a = H.HocVien(db, 10, true);
        var b = H.HocVien(db, 10, true);
        var cho = H.HocVien(db, 10, true);
        db.DangKyLops.AddRange(
            new DangKyLop { HocVienId = a.Id, LopHocId = lop.Id, TrangThai = TrangThaiDangKy.DaKichHoat },
            new DangKyLop { HocVienId = b.Id, LopHocId = lop.Id, TrangThai = TrangThaiDangKy.DaKichHoat },
            new DangKyLop { HocVienId = cho.Id, LopHocId = lop.Id, TrangThai = TrangThaiDangKy.ChoDuyet });
        db.SaveChanges();

        var vm = await LayBaoCao(AdminCua(db));

        var dong = Assert.Single(vm.SiSoTheoLop);
        Assert.Equal(2, dong.SiSo);
        Assert.Equal(15, dong.ToiDa);
    }

    [Fact]
    public async Task TC_FR09_03_ChuyenCanTheoThang_DemDungTungTrangThai()
    {
        var db = H.NewDb();
        var hlv = H.Hlv(db, "hlv_bc3");
        var lop = H.Lop(db, hlv, 15);
        var san = new San { Ten = "San A", DiaChi = "Trung tam" };
        db.Sans.Add(san);
        db.SaveChanges();
        var homNay = DateTime.Today;
        var ca = new CaHoc
        {
            LopHocId = lop.Id,
            SanId = san.Id,
            HlvId = hlv.Id,
            GioBatDau = new DateTime(homNay.Year, homNay.Month, 1, 17, 0, 0),
            GioKetThuc = new DateTime(homNay.Year, homNay.Month, 1, 18, 0, 0)
        };
        db.CaHocs.Add(ca);
        db.SaveChanges();

        var h1 = H.HocVien(db, 10, true);
        var h2 = H.HocVien(db, 10, true);
        var h3 = H.HocVien(db, 10, true);
        db.DiemDanhs.AddRange(
            new DiemDanhEntity { CaHocId = ca.Id, HocVienId = h1.Id, TrangThai = TrangThaiDiemDanh.CoMat, ThoiGianLuu = DateTime.Now },
            new DiemDanhEntity { CaHocId = ca.Id, HocVienId = h2.Id, TrangThai = TrangThaiDiemDanh.VangCoPhep, ThoiGianLuu = DateTime.Now },
            new DiemDanhEntity { CaHocId = ca.Id, HocVienId = h3.Id, TrangThai = TrangThaiDiemDanh.VangKhongPhep, ThoiGianLuu = DateTime.Now });
        db.SaveChanges();

        var vm = await LayBaoCao(AdminCua(db), homNay.Month, homNay.Year);

        var cc = Assert.Single(vm.ChuyenCan);
        Assert.Equal(3, cc.SoLuot);
        Assert.Equal(1, cc.CoMat);
        Assert.Equal(1, cc.VangCoPhep);
        Assert.Equal(1, cc.VangKhongPhep);
    }

    [Fact]
    public async Task TC_FR09_04_ThangNamNgoaiKhoang_DungThangHienTai()
    {
        var db = H.NewDb();

        var vm = await LayBaoCao(AdminCua(db), 13, 1999);

        Assert.Equal(DateTime.Today.Month, vm.Thang);
        Assert.Equal(DateTime.Today.Year, vm.Nam);
    }

    [Fact]
    public async Task TC_FR09_05_TongThuThang_ChiTinhHoaDonDaThanhToanTrongThang()
    {
        var (db, _, _, hp) = DungCanhHocPhi();
        db.HoaDons.AddRange(
            new HoaDon { HocPhiId = hp.Id, MaHoaDon = "HD0001", SoTien = 700_000m, TrangThai = TrangThaiHoaDon.DaThanhToan, NgayDong = DateTime.Now },
            new HoaDon { HocPhiId = hp.Id, MaHoaDon = "HD0002", SoTien = 300_000m, TrangThai = TrangThaiHoaDon.DaThanhToan, NgayDong = DateTime.Now.AddYears(-1) },
            new HoaDon { HocPhiId = hp.Id, MaHoaDon = "HD0003", SoTien = 200_000m, TrangThai = TrangThaiHoaDon.ChoXacNhan });
        db.SaveChanges();

        var vm = await LayBaoCao(AdminCua(db));

        Assert.Equal(700_000m, vm.TongThuThang);
    }

    
    // FR-08: cổng phụ huynh (gọi PhuHuynhController thật)
    private static PhuHuynhController PhuHuynhCua(BongRoContext db, HocVien con)
    {
        var ph = db.PhuHuynhs.Single(p => p.Id == con.PhuHuynhId);
        var s = new FakeSession();
        s.SetInt32("UserId", ph.NguoiDungId);
        return H.Setup(new PhuHuynhController(db), s);
    }

    [Fact]
    public async Task TC_FR08_02_PhuHuynhXemDuocConCuaMinh()
    {
        var db = H.NewDb();
        var con = H.HocVien(db, 10, true);
        var c = PhuHuynhCua(db, con);

        var v = Assert.IsType<ViewResult>(await c.Index(null));
        var vm = Assert.IsType<PhuHuynhHomeVM>(v.Model);

        Assert.Single(vm.DanhSachCon);
        Assert.Equal(con.Id, vm.HocVienDangChonId);
    }

    [Fact]
    public async Task TC_FR08_03_PhuHuynhA_KhongXemDuocConCuaPhuHuynhB()
    {
        var db = H.NewDb();
        var hlv = H.Hlv(db, "hlv_ph3");
        var lop = H.Lop(db, hlv, 10);
        var san = new San { Ten = "San A", DiaChi = "Trung tam" };
        db.Sans.Add(san);
        db.SaveChanges();
        var conA = H.HocVien(db, 10, true);
        var conB = H.HocVien(db, 10, true);
        db.DangKyLops.Add(new DangKyLop { HocVienId = conB.Id, LopHocId = lop.Id, TrangThai = TrangThaiDangKy.DaKichHoat });
        db.CaHocs.Add(new CaHoc
        {
            LopHocId = lop.Id,
            SanId = san.Id,
            HlvId = hlv.Id,
            GioBatDau = DateTime.Now.AddDays(1),
            GioKetThuc = DateTime.Now.AddDays(1).AddHours(1)
        });
        db.SaveChanges();
        var c = PhuHuynhCua(db, conA);

        // A gọi trực tiếp với hocVienId của con B
        var v = Assert.IsType<ViewResult>(await c.LichHoc(conB.Id));
        var vm = Assert.IsType<PhuHuynhLichHocVM>(v.Model);

        Assert.NotEqual(conB.Id, vm.HocVienDangChonId);
        Assert.True(vm.DanhSachCaHoc == null || !vm.DanhSachCaHoc.Any());
    }

    [Fact]
    public async Task TC_FR08_04_PhuHuynhXemHocPhiVaHoaDonCuaCon()
    {
        var (db, _, hv, hp) = DungCanhHocPhi();
        db.HoaDons.Add(new HoaDon { HocPhiId = hp.Id, MaHoaDon = "HD0001", SoTien = 1_000_000m, TrangThai = TrangThaiHoaDon.ChoXacNhan });
        db.SaveChanges();
        var c = PhuHuynhCua(db, hv);

        var v = Assert.IsType<ViewResult>(await c.HocPhi(null));
        var vm = Assert.IsType<PhuHuynhHocPhiVM>(v.Model);

        var dong = Assert.Single(vm.DanhSachHocPhi);
        Assert.Equal("HD0001", dong.MaHoaDon);
        Assert.Equal(1_000_000m, dong.SoTien!.Value);
    }

    [Fact]
    public async Task TC_FR08_05_ChuaDangNhap_KhongCoCon()
    {
        var db = H.NewDb();
        H.HocVien(db, 10, true);
        var c = H.Setup(new PhuHuynhController(db), new FakeSession());   // phiên rỗng

        var v = Assert.IsType<ViewResult>(await c.Index(null));
        var vm = Assert.IsType<PhuHuynhHomeVM>(v.Model);

        Assert.Empty(vm.DanhSachCon);
    }
    // =====================================================================
    // FR-10: nhắc lịch học qua email (NhacLichService)
    // =====================================================================
    private const string EmailPhuHuynh = "phuhuynh@example.com";

    private static (BongRoContext Db, NhacLichService Svc, DemEmail Mail, CaHoc Ca) DungCanhNhacLich(double gioToi = 5, bool coEmail = true)
    {
        var db = H.NewDb();
        H.User(db, "admin_nl", VaiTros.Admin, "x");
        var hlv = H.Hlv(db, "hlv_nl");
        var lop = H.Lop(db, hlv, 10);
        var san = new San { Ten = "San A", DiaChi = "Trung tam" };
        db.Sans.Add(san);
        db.SaveChanges();

        var hv = H.HocVien(db, 10, true);
        var ph = db.PhuHuynhs.Single(p => p.Id == hv.PhuHuynhId);
        var nguoiDung = db.NguoiDungs.Single(u => u.Id == ph.NguoiDungId);
        if (coEmail) nguoiDung.Email = EmailPhuHuynh;
        db.DangKyLops.Add(new DangKyLop { HocVienId = hv.Id, LopHocId = lop.Id, TrangThai = TrangThaiDangKy.DaKichHoat });

        var ca = new CaHoc
        {
            LopHocId = lop.Id,
            SanId = san.Id,
            HlvId = hlv.Id,
            GioBatDau = DateTime.Now.AddHours(gioToi),
            GioKetThuc = DateTime.Now.AddHours(gioToi + 1)
        };
        db.CaHocs.Add(ca);
        db.SaveChanges();

        var mail = new DemEmail();
        return (db, new NhacLichService(db, mail), mail, ca);
    }

    [Fact]
    public async Task TC_FR10_02_CaTrong24Gio_GuiEmailChoPhuHuynh()
    {
        var (db, svc, mail, ca) = DungCanhNhacLich(5);

        var so = await svc.GuiAsync(DateTime.Now);

        Assert.Equal(1, so);
        var thu = Assert.Single(mail.DaGui);
        Assert.Equal(EmailPhuHuynh, thu.To);
        Assert.Contains("Lop A", thu.Body);
        Assert.Single(db.NhatKys.Where(n => n.DoiTuongId == ca.Id));
    }

    [Fact]
    public async Task TC_FR10_03_GoiHaiLan_KhongGuiTrung()
    {
        var (_, svc, mail, _) = DungCanhNhacLich(5);

        await svc.GuiAsync(DateTime.Now);
        var lanHai = await svc.GuiAsync(DateTime.Now);

        Assert.Equal(0, lanHai);
        Assert.Single(mail.DaGui);
    }

    [Fact]
    public async Task TC_FR10_04_CaDaHuy_KhongGui()
    {
        var (db, svc, mail, ca) = DungCanhNhacLich(5);
        ca.TrangThai = TrangThaiCa.DaHuy;
        db.SaveChanges();

        Assert.Equal(0, await svc.GuiAsync(DateTime.Now));
        Assert.Empty(mail.DaGui);
    }

    [Fact]
    public async Task TC_FR10_05_CaCachHon24Gio_ChuaGui()
    {
        var (_, svc, mail, _) = DungCanhNhacLich(30);

        Assert.Equal(0, await svc.GuiAsync(DateTime.Now));
        Assert.Empty(mail.DaGui);
    }

    [Fact]
    public async Task TC_FR10_06_PhuHuynhKhongCoEmail_BoQua()
    {
        var (_, svc, mail, _) = DungCanhNhacLich(5, coEmail: false);

        Assert.Equal(0, await svc.GuiAsync(DateTime.Now));
        Assert.Empty(mail.DaGui);
    }
}