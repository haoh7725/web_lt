using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Mvc;
using Project_LTW.Models;
using System.Data.Entity;
using System.Data.SqlClient;

namespace Project_LTW.Controllers
{
    public class PaymentController : Controller
    {
        FashionWebEntities db = new FashionWebEntities();

        private string GetIdSuffix()
        {
            return DateTime.Now.Ticks.ToString().Substring(10);
        }

        [HttpGet]
        public ActionResult Index()
        {
            if (Session["User"] == null) return RedirectToAction("Login", "User");

            var cart = Session["Cart"] as Cart;
            if (cart == null || cart.list == null || !cart.list.Any())
                return RedirectToAction("Index", "Cart");

            var userSession = Session["User"] as CUSTOMER;
            var currentUser = db.CUSTOMERs.Include(c => c.ADDRESSes)
                                          .FirstOrDefault(c => c.KHACHHANGID == userSession.KHACHHANGID);

            ViewBag.Cart = cart.list;
            ViewBag.User = currentUser;
            ViewBag.Addresses = currentUser?.ADDRESSes.ToList();
            ViewBag.Total = cart.TongTien();

            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Index(string ShipName, string ShipPhone, string ShipAddress,
                                  string Note, string addressOption, string PaymentMethod)
        {
            var cart = Session["Cart"] as Cart;
            var userSession = Session["User"] as CUSTOMER;

            if (userSession == null) return RedirectToAction("Login", "User");
            if (cart == null || cart.list == null || !cart.list.Any())
                return RedirectToAction("Index", "Cart");

            // Setup ViewBag cho trường hợp lỗi
            var currentUser = db.CUSTOMERs.Include(c => c.ADDRESSes)
                                          .FirstOrDefault(c => c.KHACHHANGID == userSession.KHACHHANGID);
            ViewBag.Cart = cart.list;
            ViewBag.Total = cart.TongTien();
            ViewBag.User = currentUser;
            ViewBag.Addresses = currentUser?.ADDRESSes.ToList();

            if (string.IsNullOrEmpty(ShipName) || string.IsNullOrEmpty(ShipPhone))
            {
                ViewBag.Error = "Vui lòng nhập đầy đủ thông tin.";
                return View();
            }

            try
            {
                string suffix = GetIdSuffix();
                string finalAddressID;
                string orderID = "DH" + suffix;
                string paymentID = "PM" + suffix;

                // ===== BƯỚC 1: XỬ LÝ ĐỊA CHỈ BẰNG RAW SQL =====
                if (!string.IsNullOrEmpty(addressOption) && addressOption.StartsWith("saved_"))
                {
                    finalAddressID = addressOption.Replace("saved_", "").Trim();

                    // Kiểm tra địa chỉ có tồn tại
                    var checkAddr = db.Database.SqlQuery<int>(
                        "SELECT COUNT(*) FROM ADDRESS WHERE DIACHIID = @p0",
                        finalAddressID).FirstOrDefault();

                    if (checkAddr == 0)
                    {
                        ViewBag.Error = "Địa chỉ không tồn tại!";
                        return View();
                    }
                }
                else
                {
                    // Tạo địa chỉ mới bằng SQL thuần
                    finalAddressID = "DC" + suffix;

                    db.Database.ExecuteSqlCommand(
                        @"INSERT INTO ADDRESS (DIACHIID, KHACHHANGID, DUONG, THANHPHO, TINH, ZIPCODE) 
                          VALUES (@p0, @p1, @p2, @p3, @p4, @p5)",
                        finalAddressID,
                        userSession.KHACHHANGID.Trim(),
                        ShipAddress ?? "Chưa cập nhật",
                        "Toàn Quốc",
                        "Việt Nam",
                        "70000"
                    );

                    System.Diagnostics.Debug.WriteLine($"✅ Đã tạo địa chỉ: {finalAddressID}");
                }

                // ===== BƯỚC 2: TẠO ĐƠN HÀNG BẰNG SQL =====
                string trangThai = (PaymentMethod == "COD")
                    ? "Chờ xác nhận (COD)"
                    : "Chờ thanh toán (CK)";

                db.Database.ExecuteSqlCommand(
                    @"INSERT INTO ORDERS (ORDERID, KHACHHANGID, DIACHIID, NGAYDAT, TONGTIEN, TRANGTHAI, GHICHU)
                      VALUES (@p0, @p1, @p2, @p3, @p4, @p5, @p6)",
                    orderID,
                    userSession.KHACHHANGID.Trim(),
                    finalAddressID,
                    DateTime.Now,
                    cart.TongTien(),
                    trangThai,
                    Note ?? ""
                );

                System.Diagnostics.Debug.WriteLine($"✅ Đã tạo đơn hàng: {orderID}");

                // ===== BƯỚC 3: NHÓM SẢN PHẨM =====
                var groupedCart = cart.list
                    .GroupBy(x => new {
                        MASP = x.MASP.Trim(),
                        MAUSAC = string.IsNullOrEmpty(x.MAUSAC) ? "Mặc định" : x.MAUSAC,
                        SIZE = string.IsNullOrEmpty(x.SIZE) ? "FreeSize" : x.SIZE
                    })
                    .Select(g => new {
                        g.Key.MASP,
                        g.Key.MAUSAC,
                        g.Key.SIZE,
                        SoLuong = g.Sum(x => x.SoLuong),
                        DonGia = g.First().DonGia
                    })
                    .ToList();

                // ===== BƯỚC 4: TẠO CHI TIẾT & CẬP NHẬT TỒN KHO =====
                foreach (var item in groupedCart)
                {
                    // Kiểm tra tồn kho
                    var tonKho = db.Database.SqlQuery<int>(
                        "SELECT SOLUONGTONKHO FROM PRODUCT WHERE SANPHAMID = @p0",
                        item.MASP
                    ).FirstOrDefault();

                    if (tonKho < item.SoLuong)
                    {
                        ViewBag.Error = $"Sản phẩm {item.MASP} không đủ hàng!";
                        return View();
                    }

                    // Tạo OrderDetail
                    db.Database.ExecuteSqlCommand(
                        @"INSERT INTO ORDERDETAIL (ORDERID, SANPHAMID, MAUSAC, SIZE, SOLUONG, DONGIA)
                          VALUES (@p0, @p1, @p2, @p3, @p4, @p5)",
                        orderID,
                        item.MASP,
                        item.MAUSAC,
                        item.SIZE,
                        item.SoLuong,
                        item.DonGia
                    );

                    // Giảm tồn kho
                    db.Database.ExecuteSqlCommand(
                        "UPDATE PRODUCT SET SOLUONGTONKHO = SOLUONGTONKHO - @p0 WHERE SANPHAMID = @p1",
                        item.SoLuong,
                        item.MASP
                    );
                }

                System.Diagnostics.Debug.WriteLine($"✅ Đã tạo {groupedCart.Count} chi tiết đơn hàng");

                // ===== BƯỚC 5: TẠO PAYMENT =====
                db.Database.ExecuteSqlCommand(
                    @"INSERT INTO PAYMENT (PAYMENTID, ORDERID, PHUONGTHUCTT, TRANGTHAITT, NGAYTT)
                      VALUES (@p0, @p1, @p2, @p3, @p4)",
                    paymentID,
                    orderID,
                    PaymentMethod,
                    "Chờ xác nhận",
                    (PaymentMethod == "COD") ? (object)DBNull.Value : DateTime.Now
                );

                System.Diagnostics.Debug.WriteLine($"✅ Đã tạo payment: {paymentID}");
                System.Diagnostics.Debug.WriteLine("✅ HOÀN TẤT ĐẶT HÀNG!");

                // Xóa giỏ hàng
                Session["Cart"] = null;

                return RedirectToAction("Success");
            }
            catch (SqlException sqlEx)
            {
                ViewBag.Error = $"Lỗi SQL: {sqlEx.Message}";
                System.Diagnostics.Debug.WriteLine($"❌ SQL Error: {sqlEx.Message}");
                System.Diagnostics.Debug.WriteLine($"❌ SQL Number: {sqlEx.Number}");
                return View();
            }
            catch (Exception ex)
            {
                ViewBag.Error = $"Lỗi: {ex.Message}";
                System.Diagnostics.Debug.WriteLine($"❌ Error: {ex.Message}");
                System.Diagnostics.Debug.WriteLine($"❌ StackTrace: {ex.StackTrace}");
                return View();
            }
        }

        public ActionResult Success()
        {
            return View();
        }
    }
}