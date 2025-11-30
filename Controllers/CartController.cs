using BE.Models;
using BE.Models.ViewModel;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using PagedList;

namespace BE.Controllers
{
    public class CartController : Controller
    {
        // GET: Cart
        private MyStoreEntities db = new MyStoreEntities();

        //Hàm lấy dịch vị giỏ hàng
        private CartService GetCartService()
        {
            return new CartService(Session);
        }

        //Hiển thị giỏ hàng không gom nhóm theo danh mục
        public ActionResult Index()
        {
            var cart = GetCartService().GetCart();
            return View(cart);
        }


        //Thêm sản phẩm vào giỏ
        public ActionResult AddToCart(int id, int quantity = 1, string returnUrl = null)
        {
            var product = db.Products.Find(id);
            if (product == null)
            {
                TempData["ErrorMessage"] = "Sản phẩm không tồn tại!";
                return Redirect(returnUrl ?? Url.Action("Index", "Home"));
            }
            
            if (quantity <= 0)
            {
                TempData["ErrorMessage"] = "Số lượng phải lớn hơn 0!";
                // Redirect về trang trước đó hoặc về Home
                if (!string.IsNullOrEmpty(returnUrl))
                {
                    return Redirect(returnUrl);
                }
                var referrer = Request.UrlReferrer?.ToString();
                if (!string.IsNullOrEmpty(referrer) && referrer.Contains("ProductDetails"))
                {
                    return RedirectToAction("ProductDetails", "Home", new { id = id });
                }
                return RedirectToAction("Index", "Home");
            }
            
            // Kiểm tra số lượng sản phẩm còn trong kho
            if (product.Quantity.HasValue && product.Quantity.Value < quantity)
            {
                TempData["ErrorMessage"] = 
                    $"Sản phẩm '{product.ProductName}' chỉ còn {product.Quantity.Value} sản phẩm trong kho. " +
                    $"Bạn đang yêu cầu {quantity} sản phẩm.";
                // Redirect về trang trước đó hoặc về Home
                if (!string.IsNullOrEmpty(returnUrl))
                {
                    return Redirect(returnUrl);
                }
                var referrer = Request.UrlReferrer?.ToString();
                if (!string.IsNullOrEmpty(referrer) && referrer.Contains("ProductDetails"))
                {
                    return RedirectToAction("ProductDetails", "Home", new { id = id });
                }
                return RedirectToAction("Index", "Home");
            }
            
            var cartService = GetCartService();
            var cart = cartService.GetCart();
            
            // Kiểm tra tổng số lượng trong giỏ hàng + số lượng mới có vượt quá kho không
            var existingItem = cart.Items.FirstOrDefault(i => i.ProductID == id);
            int totalQuantityInCart = existingItem != null ? existingItem.Quantity + quantity : quantity;
            
            if (product.Quantity.HasValue && product.Quantity.Value < totalQuantityInCart)
            {
                TempData["ErrorMessage"] = 
                    $"Sản phẩm '{product.ProductName}' chỉ còn {product.Quantity.Value} sản phẩm trong kho. " +
                    $"Bạn đã có {existingItem?.Quantity ?? 0} sản phẩm trong giỏ hàng và đang thêm {quantity} sản phẩm.";
                // Redirect về trang trước đó hoặc về Cart
                if (!string.IsNullOrEmpty(returnUrl))
                {
                    return Redirect(returnUrl);
                }
                return RedirectToAction("Index");
            }
            
            cart.AddItem(product.ProductID, product.ProductImage,
                product.ProductName, product.ProductPrice, quantity, product.Category.CategoryName);
            
            // Lưu lại vào session
            Session["Cart"] = cart;
            
            TempData["SuccessMessage"] = $"Đã thêm '{product.ProductName}' vào giỏ hàng!";
            
            // Redirect về trang trước đó hoặc về Cart
            if (!string.IsNullOrEmpty(returnUrl))
            {
                return Redirect(returnUrl);
            }
            return RedirectToAction("Index");
        }

        //Xóa sản phẩm khỏi giỏ
        public ActionResult RemoveFromCart(int id)
        {
            var cartService = GetCartService();
            cartService.GetCart().RemoveItem(id);
            return RedirectToAction("Index");
        }

        //Làm trống giỏ hàng
        public ActionResult ClearCart()
        {
            var cartService = GetCartService();
            cartService.ClearCart();
            return RedirectToAction("Index");
        }

        [HttpPost]
        public ActionResult UpdateQuantity(int id, int quantity)
        {
            if (quantity <= 0)
            {
                TempData["ErrorMessage"] = "Số lượng phải lớn hơn 0!";
                return RedirectToAction("Index");
            }
            
            // Kiểm tra số lượng sản phẩm còn trong kho
            var product = db.Products.Find(id);
            if (product == null)
            {
                TempData["ErrorMessage"] = "Sản phẩm không tồn tại!";
                return RedirectToAction("Index");
            }
            
            if (product.Quantity.HasValue && product.Quantity.Value < quantity)
            {
                TempData["ErrorMessage"] = 
                    $"Sản phẩm '{product.ProductName}' chỉ còn {product.Quantity.Value} sản phẩm trong kho. " +
                    $"Bạn đang yêu cầu {quantity} sản phẩm.";
                return RedirectToAction("Index");
            }
            
            // Cập nhật số lượng trong giỏ hàng
            var cartService = GetCartService();
            var cart = cartService.GetCart();
            cart.UpdateQuantity(id, quantity);
            
            // Lưu lại vào session
            Session["Cart"] = cart;
            
            TempData["SuccessMessage"] = "Đã cập nhật số lượng sản phẩm!";
            return RedirectToAction("Index");
        }
    }
}