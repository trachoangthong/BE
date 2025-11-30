using BE.Models;
using BE.Models.ViewModel;
using System;
using System.Collections.Generic;
using System.Data.Entity.Validation;
using System.Linq;
using System.Reflection;
using System.Web;
using System.Web.Mvc;

namespace BE.Controllers
{
    public class OrderController : Controller
    {
        // GET: Order
        private MyStoreEntities db = new MyStoreEntities();

        //GET: Order/Checkout
       
        public ActionResult Checkout()
        {
            //Kiểm tra giỏ hàng trong session
            //nếu giỏ hàng rỗng hoặc không có sản phẩm thì chuyển hướng về trang chủ
            var cart = Session["Cart"] as Cart;
            if (cart == null)
            {
                return RedirectToAction("Index", "Home");
            }
            //xác thực người dùng đã đăng nhập chưa, neeus chưa thì chuyển hướng tới trang đăng nhập
            var user = db.Users.SingleOrDefault(u => u.Username == User.Identity.Name);
            if (user == null)
            {
                return RedirectToAction("Login", "Account");
            }
            //Lấy thông tin khách hàng từ CSDL, nếu chưa thì chuyển hướng tới trang Đăng nhập
            //Nếu có rồi thì lấy địa chỉ của khách hàng và gán vào ShippingAddress của CheckoutVM
            var customer = db.Customers.SingleOrDefault(c => c.Username == user.Username);
            if (customer == null) { return RedirectToAction("Login", "Account"); }

            // Kiểm tra số lượng sản phẩm trước khi hiển thị form checkout
            var productIds = cart.Items.Select(i => i.ProductID).ToList();
            var productsInDb = db.Products.Where(p => productIds.Contains(p.ProductID)).ToList();
            
            foreach (var item in cart.Items)
            {
                var product = productsInDb.FirstOrDefault(p => p.ProductID == item.ProductID);
                if (product == null)
                {
                    product = db.Products.Find(item.ProductID);
                }
                
                if (product != null && product.Quantity.HasValue)
                {
                    if (product.Quantity.Value <= 0)
                    {
                        TempData["ErrorMessage"] = $"Sản phẩm '{item.ProductName}' đã hết hàng trong kho.";
                        return RedirectToAction("Index", "Cart");
                    }
                    else if (product.Quantity.Value < item.Quantity)
                    {
                        TempData["ErrorMessage"] = 
                            $"Sản phẩm '{item.ProductName}' chỉ còn {product.Quantity.Value} sản phẩm trong kho. " +
                            $"Bạn đang yêu cầu {item.Quantity} sản phẩm.";
                        return RedirectToAction("Index", "Cart");
                    }
                }
            }
            
            var model = new CheckoutVM //Tạo dữ liệu hiển thị cho Checkout
            {
                CartItems = cart.Items.ToList(), // Lấy danh sách sản phẩm trong giỏ hàng
                TotalAmount = cart.Items.Sum(item => item.TotalPrice), //Tổng giá trị của các mặt hàng trong giỏ
                OrderDate = DateTime.Now, //Mặc định lấy bằng thời điểm đặt hàng
                ShippingAddress = customer.CustomerAddress ?? "", //Lấy địa chỉ mặc định từ bảng Customer
                PaymentMethod = "Ship COD", // Luôn là Ship COD
                ShippingMethod = "Giao hàng tiết kiệm", // Giá trị mặc định
                Username = customer.Username //Lấy tên đăng nhập từ bảng Customer
            };
            return View(model);
        }

        //POST: Order/Checkout
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize]
        public ActionResult Checkout(CheckoutVM model)
        {
            if (ModelState.IsValid)
            {
                var cart = Session["Cart"] as Cart;
                //Nếu giỏ hàng rỗng sẽ điều hướng tới trang Home
                if (cart == null) { return RedirectToAction("Index", "Home"); }

                //Nếu người dùng chưa đăng nhập thì sẽ điều hướng tới trang Login
                var user = db.Users.SingleOrDefault(u => u.Username == User.Identity.Name);
                if (user == null) { return RedirectToAction("Login", "Account"); }

                //Nếu khách hàng không khớp với tên đăng nhập, sẽ điều hướng tới trang login
                var customer = db.Customers.SingleOrDefault(c => c.Username == user.Username);
                if (customer == null) { return RedirectToAction("Login", "Account"); }

                // Luôn sử dụng Ship COD làm phương thức thanh toán
                string paymentMethod = "Ship COD";
                string paymentStatus = "Ship COD - Thanh toán khi nhận hàng";

                // Kiểm tra giỏ hàng có sản phẩm không
                if (cart == null || cart.Items == null || !cart.Items.Any())
                {
                    ModelState.AddModelError("", "Giỏ hàng của bạn đang trống!");
                    return RedirectToAction("Index", "Cart");
                }

                // Đảm bảo tất cả các trường required đều có giá trị
                var shippingAddress = !string.IsNullOrWhiteSpace(model.ShippingAddress) 
                    ? model.ShippingAddress.Trim() 
                    : (!string.IsNullOrWhiteSpace(customer.CustomerAddress) 
                        ? customer.CustomerAddress.Trim() 
                        : "Chưa có địa chỉ");
                
                // PaymentMethod luôn là "Ship COD"
                // paymentMethod đã được set ở trên = "Ship COD"
                
                var shippingMethod = !string.IsNullOrWhiteSpace(model.ShippingMethod) 
                    ? model.ShippingMethod.Trim() 
                    : "Giao hàng tiết kiệm";

                // Validate các giá trị
                if (string.IsNullOrWhiteSpace(shippingAddress))
                {
                    ModelState.AddModelError("ShippingAddress", "Vui lòng nhập địa chỉ giao hàng");
                    return View(model);
                }

                //Tạo danh sách OrderDetails và kiểm tra số lượng sản phẩm
                var orderDetails = new List<OrderDetail>();
                
                // Reload tất cả products từ database để đảm bảo có dữ liệu mới nhất
                var productIds = cart.Items.Select(i => i.ProductID).ToList();
                var productsInDb = db.Products.Where(p => productIds.Contains(p.ProductID)).ToList();
                
                foreach (var item in cart.Items)
                {
                    if (item.Quantity <= 0)
                    {
                        ModelState.AddModelError("", $"Số lượng sản phẩm '{item.ProductName}' không hợp lệ!");
                        return View(model);
                    }
                    if (item.UnitPrice <= 0)
                    {
                        ModelState.AddModelError("", $"Giá sản phẩm '{item.ProductName}' không hợp lệ!");
                        return View(model);
                    }
                    
                    // Lấy product từ database (đảm bảo có dữ liệu mới nhất)
                    var product = productsInDb.FirstOrDefault(p => p.ProductID == item.ProductID);
                    if (product == null)
                    {
                        // Nếu không tìm thấy trong list đã load, thử tìm lại
                        product = db.Products.Find(item.ProductID);
                        if (product == null)
                        {
                            ModelState.AddModelError("", $"Sản phẩm '{item.ProductName}' không tồn tại!");
                            return View(model);
                        }
                    }
                    
                    // Kiểm tra số lượng sản phẩm còn đủ không
                    // Nếu Quantity là null, coi như không giới hạn (có thể bỏ qua kiểm tra)
                    // Nếu Quantity có giá trị, kiểm tra xem còn đủ không
                    if (product.Quantity.HasValue)
                    {
                        if (product.Quantity.Value <= 0)
                        {
                            ModelState.AddModelError("", 
                                $"Sản phẩm '{item.ProductName}' đã hết hàng trong kho.");
                            return View(model);
                        }
                        else if (product.Quantity.Value < item.Quantity)
                        {
                            ModelState.AddModelError("", 
                                $"Sản phẩm '{item.ProductName}' chỉ còn {product.Quantity.Value} sản phẩm trong kho. " +
                                $"Bạn đang yêu cầu {item.Quantity} sản phẩm.");
                            return View(model);
                        }
                    }
                    
                    // Tạo OrderDetail
                    // TotalPrice là computed column (Quantity * UnitPrice), không cần set
                    var orderDetail = new OrderDetail
                    {
                        ProductID = item.ProductID,
                        Quantity = item.Quantity,
                        UnitPrice = item.UnitPrice,
                        TotalPrice = null // Computed column, để null để DB tự tính
                    };
                    orderDetails.Add(orderDetail);
                }

                //Tạo đơn hàng
                // Lưu ý: Database chỉ có PaymentStatus và ShippingAddress
                // PaymentMethod và DeliveryMethod không có trong database
                // Lưu thông tin PaymentMethod và DeliveryMethod vào PaymentStatus
                var paymentStatusWithDetails = $"{paymentStatus} | Phương thức: {paymentMethod} | Giao hàng: {shippingMethod}";
                
                var order = new Order
                {
                    CustomerID = customer.CustomerID,
                    OrderDate = model.OrderDate.Date, // Chỉ lấy phần Date (bỏ Time) vì DB dùng DATE type
                    TotalAmount = model.TotalAmount,
                    PaymentStatus = paymentStatusWithDetails, // Lưu kết hợp thông tin
                    ShippingAddress = shippingAddress ?? "Chưa có địa chỉ", // Đảm bảo không null
                    OrderDetails = orderDetails
                    // KHÔNG set PaymentMethod và DeliveryMethod vì database không có 2 cột này
                };
                
                // Validate trước khi lưu
                // PaymentMethod luôn là "Ship COD", không cần validate
                if (string.IsNullOrWhiteSpace(shippingMethod))
                {
                    ModelState.AddModelError("ShippingMethod", "Vui lòng chọn phương thức giao hàng");
                    return View(model);
                }
                if (string.IsNullOrWhiteSpace(shippingAddress))
                {
                    ModelState.AddModelError("ShippingAddress", "Vui lòng nhập địa chỉ giao hàng");
                    return View(model);
                }

                //Lưu đơn hàng vào CSDL
                try
                {
                    // Validate Order trước khi lưu
                    if (order.OrderDetails == null || !order.OrderDetails.Any())
                    {
                        ModelState.AddModelError("", "Đơn hàng không có sản phẩm nào!");
                        return View(model);
                    }
                    
                    db.Orders.Add(order);
                    db.SaveChanges();
                    
                    // Trừ số lượng sản phẩm sau khi đặt hàng thành công
                    // Sử dụng transaction để đảm bảo tính nhất quán
                    foreach (var item in cart.Items)
                    {
                        // Reload product từ database để đảm bảo có dữ liệu mới nhất
                        // (vì có thể đã bị thay đổi bởi đơn hàng khác)
                        var product = db.Products.Find(item.ProductID);
                        if (product != null)
                        {
                            if (product.Quantity.HasValue)
                            {
                                // Trừ số lượng sản phẩm (không cho phép âm)
                                int oldQuantity = product.Quantity.Value;
                                int newQuantity = Math.Max(0, oldQuantity - item.Quantity);
                                product.Quantity = newQuantity;
                                
                                System.Diagnostics.Debug.WriteLine(
                                    $"Trừ quantity: ProductID={item.ProductID}, ProductName={item.ProductName}, " +
                                    $"Quantity cũ={oldQuantity}, Quantity mới={newQuantity}, " +
                                    $"Đã trừ={item.Quantity}");
                            }
                            else
                            {
                                // Nếu Quantity là null, có thể là chưa có trong database
                                // Bỏ qua hoặc log warning
                                System.Diagnostics.Debug.WriteLine(
                                    $"Warning: ProductID={item.ProductID} không có Quantity (null)");
                            }
                        }
                    }
                    
                    // Lưu thay đổi số lượng sản phẩm
                    db.SaveChanges();
                }
                catch (DbEntityValidationException ex)
                {
                    // Lấy chi tiết lỗi validation và hiển thị
                    var errorMessages = new List<string>();
                    foreach (var validationErrors in ex.EntityValidationErrors)
                    {
                        var entityName = validationErrors.Entry.Entity.GetType().Name;
                        var entityState = validationErrors.Entry.State;
                        
                        // Lấy giá trị hiện tại của entity để debug
                        var entity = validationErrors.Entry.Entity;
                        var currentValues = new List<string>();
                        foreach (var prop in entity.GetType().GetProperties())
                        {
                            try
                            {
                                var value = prop.GetValue(entity);
                                currentValues.Add($"{prop.Name}={value}");
                            }
                            catch { }
                        }
                        
                        foreach (var validationError in validationErrors.ValidationErrors)
                        {
                            var errorMsg = $"[{entityName}] {validationError.PropertyName}: {validationError.ErrorMessage}";
                            errorMessages.Add(errorMsg);
                            ModelState.AddModelError("", errorMsg);
                            
                            // Log chi tiết
                            System.Diagnostics.Debug.WriteLine($"=== VALIDATION ERROR ===");
                            System.Diagnostics.Debug.WriteLine($"Entity: {entityName}");
                            System.Diagnostics.Debug.WriteLine($"State: {entityState}");
                            System.Diagnostics.Debug.WriteLine($"Property: {validationError.PropertyName}");
                            System.Diagnostics.Debug.WriteLine($"Error: {validationError.ErrorMessage}");
                            System.Diagnostics.Debug.WriteLine($"Current Values: {string.Join(", ", currentValues)}");
                        }
                    }
                    // Log chi tiết để debug
                    var fullError = "Lỗi validation khi lưu đơn hàng:\n" + string.Join("\n", errorMessages);
                    System.Diagnostics.Debug.WriteLine("=== ALL VALIDATION ERRORS ===");
                    System.Diagnostics.Debug.WriteLine(fullError);
                    
                    // Hiển thị lỗi chi tiết cho user
                    var userFriendlyError = "Không thể lưu đơn hàng. Vui lòng kiểm tra:\n" + 
                        string.Join("\n", errorMessages.Take(5)); // Chỉ hiển thị 5 lỗi đầu
                    TempData["ErrorMessage"] = userFriendlyError;
                    ModelState.AddModelError("", userFriendlyError);
                    return View(model);
                }
                catch (Exception ex)
                {
                    var errorMsg = "Có lỗi xảy ra khi lưu đơn hàng: " + ex.Message;
                    if (ex.InnerException != null)
                    {
                        errorMsg += " | Inner: " + ex.InnerException.Message;
                    }
                    System.Diagnostics.Debug.WriteLine("=== EXCEPTION ===");
                    System.Diagnostics.Debug.WriteLine(errorMsg);
                    System.Diagnostics.Debug.WriteLine(ex.StackTrace);
                    ModelState.AddModelError("", errorMsg);
                    TempData["ErrorMessage"] = errorMsg;
                    return View(model);
                }
                //Xóa giỏ hàng sau khi đặt hàng thành công
                Session["Cart"] = null;
                //Điều hướng tới trang xác nhận đơn hàng
                return RedirectToAction("OrderSuccess", new { id = order.OrderID });
            }
            return View(model);
        }

        public ActionResult OrderSuccess(int? id)
        {
            if (id == null)
            {
                return RedirectToAction("Index", "Home");
            }

            var order = db.Orders
                          .Include("OrderDetails.Product")
                          .SingleOrDefault(o => o.OrderID == id);

            if (order == null)
            {
                return HttpNotFound();
            }
            return View(order);
        }

        [Authorize]
        public ActionResult OrderHistory()
        {
            // 1. Lấy username của người dùng đang đăng nhập
            var tenDangNhap = User.Identity.Name;

            // 2. Tìm CustomerID từ username
            var customer = db.Customers.SingleOrDefault(c => c.Username == tenDangNhap);

            // 3. Kiểm tra xem customer có tồn tại không
            if (customer == null)
            {
                // Nếu không tìm thấy thông tin khách hàng, có thể đưa về trang chủ
                return RedirectToAction("Index", "Home");
            }

            // 4. Lấy tất cả đơn hàng của khách hàng này
            // Sắp xếp theo ngày mới nhất lên trên
            var orders = db.Orders
                           .Where(o => o.CustomerID == customer.CustomerID)
                           .OrderByDescending(o => o.OrderDate)
                           .ToList(); // Lấy danh sách

            // 5. Gửi danh sách đơn hàng này tới View
            return View(orders);
        }
    }
}