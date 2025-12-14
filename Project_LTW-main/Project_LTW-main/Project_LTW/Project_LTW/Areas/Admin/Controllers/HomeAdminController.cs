using System;
using System.Linq;
using System.Web.Mvc;
using Project_LTW.Models;

namespace Project_LTW.Areas.Admin.Controllers
{
    [CheckStaff] // Cả Admin và Staff đều vào được
    public class HomeAdminController : Controller
    {
        FashionWebEntities db = new FashionWebEntities();

        public ActionResult Index()
        {
            // Kiểm tra role
            var staff = Session["AdminUser"] as STAFF;
            bool isAdmin = (staff != null && staff.CHUCVU == "Quản lý");

            ViewBag.IsAdmin = isAdmin;

            // Thống kê chung
            ViewBag.SoLuongSanPham = db.PRODUCTs.Count();
            ViewBag.DonHangMoi = db.ORDERS.Where(x => x.TRANGTHAI == "Chờ xử lý" || x.TRANGTHAI == "Chờ xác nhận").Count();
            ViewBag.SoLuongKhachHang = db.CUSTOMERs.Count();
            ViewBag.SoLuongDanhMuc = db.CATEGORies.Count();

            return View();
        }

        public ActionResult Logout()
        {
            Session["AdminUser"] = null;
            Session["MANV"] = null;
            return RedirectToAction("Index", "Home", new { area = "" });
        }
    }
}