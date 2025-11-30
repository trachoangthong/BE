using BE.Models;
using BE.Models.ViewModel;
using System;
using System.Collections.Generic;
using System.Data.Entity.Validation;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using System.Web.Security;

namespace BE.Controllers
{
    public class AccountController : Controller
    {
        // GET: Account
        private MyStoreEntities db = new MyStoreEntities();

        // GET: Account/Register
        public ActionResult Register()
        {
            return View();
        }

        // POST: Account/Register
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Register(RegisterVM model)
        {
            if (ModelState.IsValid)
            {
                //kiểm tra xem tên đăng nhập đã tồn tại chưa
                var existingUser = db.Users.SingleOrDefault(u => u.Username == model.Username);
                if (existingUser != null)
                {
                    ModelState.AddModelError("Username", "Tên đăng nhập này đã tồn tại!");
                    return View(model);
                }

                //nếu chưa tồn tại thì tạo bản ghi thông tin tài khoản trong bảng User
                var user = new User
                {
                    Username = model.Username,
                    Password = model.Password, // Lưu ý: Nên mã hóa mật khẩu trước khi lưu
                    UserRole = "C" // C: customer, A: admin (theo DB schema)
                };
                db.Users.Add(user);

                //và tạo bản ghi thông tin khách hàng trong bảng Customer
                var customer = new Customer
                {
                    CustomerName = model.CustomerName,
                    CustomerEmail = model.CustomerEmail,
                    CustomerPhone = model.CustomerPhone,
                    CustomerAddress = model.CustomerAddress,
                    Username = model.Username,
                };
                db.Customers.Add(customer);

                // Lưu thông tin tài khoản và thông tin khách hàng vào CSDL
                try
                {
                    db.SaveChanges();
                    TempData["SuccessMessage"] = "Đăng ký thành công! Vui lòng đăng nhập.";
                    // Redirect đến Login mà không có returnUrl để tránh redirect không mong muốn
                    return RedirectToAction("Login", "Account", new { });
                }
                catch (Exception ex)
                {
                    ModelState.AddModelError("", "Có lỗi xảy ra khi đăng ký. Vui lòng thử lại!");
                    // Log error nếu cần
                    return View(model);
                }
            }

            return View(model);
        }
        // GET: Account/Login
        public ActionResult Login()
        {
            return View();
        }

        // POST: Account/Login
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Login(LoginVM model)
        {
            if (ModelState.IsValid)
            {
                var user = db.Users.SingleOrDefault(u => u.Username == model.Username
                                                      && u.Password == model.Password
                                                      && u.UserRole == "C"); // C: customer, A: admin
                if (user != null)
                {
                    // 1. Lấy thông tin khách hàng từ username
                    var customer = db.Customers.SingleOrDefault(c => c.Username == user.Username);

                    // 2. Lưu thông tin vào Session
                    Session["Username"] = user.Username;
                    Session["UserRole"] = user.UserRole;

                    if (customer != null)
                    {
                        Session["CustomerName"] = customer.CustomerName;
                    }
                    else
                    {
                        Session["CustomerName"] = user.Username;
                    }

                    // Lưu thông tin xác thực người dùng vào cookie
                    FormsAuthentication.SetAuthCookie(user.Username, false);

                    return RedirectToAction("Index", "Home");
                }
                else
                {
                    // Thông báo lỗi khi đăng nhập sai
                    ModelState.AddModelError("", "Tên đăng nhập hoặc mật khẩu không đúng!");
                }
            }
            return View(model);
        }
        // GET: Account/Logout
        public ActionResult Logout()
        {
            Session.Clear(); // Xóa tất cả thông tin Session
            FormsAuthentication.SignOut(); // Hủy cookie xác thực
            return RedirectToAction("Index", "Home"); // Quay về trang chủ
        }
    }
}