using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using RetroVideoGameStore.Data;
using RetroVideoGameStore.Models;
using Stripe;
using Stripe.Checkout;

namespace RetroVideoGameStore.Controllers
{
    public class ShopController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IConfiguration _configuration;

        public ShopController(ApplicationDbContext context, IConfiguration configuration)
        {
            _context = context;
            _configuration = configuration;
        }

        // GET: /Shop
        public IActionResult Index()
        {
            try
            {
                var categories = _context.Categories
                    .OrderBy(c => c.Name)
                    .ToList();

                return View(categories);
            }
            catch (Exception ex)
            {
                return Content("Shop Index Error:\n\n" + ex.ToString());
            }
        }

        // GET: /Shop/Browse/3
        public IActionResult Browse(int id)
        {
            try
            {
                var products = _context.Products
                    .Where(p => p.CategoryId == id)
                    .OrderBy(p => p.Name)
                    .ToList();

                return View(products);
            }
            catch (Exception ex)
            {
                return Content("Shop Browse Error:\n\n" + ex.ToString());
            }
        }

        // POST: /Shop/AddToCart
        [HttpPost]
        public IActionResult AddToCart(int ProductId, int Quantity)
        {
            if (Quantity <= 0)
            {
                Quantity = 1;
            }

            var product = _context.Products.Find(ProductId);

            if (product == null)
            {
                return NotFound("Product not found.");
            }

            var price = product.Price;
            var customerId = GetCustomerId();

            var cartItem = _context.Carts
                .SingleOrDefault(c => c.ProductId == ProductId && c.CustomerId == customerId);

            if (cartItem != null)
            {
                cartItem.Quantity += Quantity;
                _context.Update(cartItem);
            }
            else
            {
                var cart = new Cart
                {
                    ProductId = ProductId,
                    Quantity = Quantity,
                    Price = price,
                    CustomerId = customerId,
                    DateCreated = DateTime.Now
                };

                _context.Carts.Add(cart);
            }

            _context.SaveChanges();
            return RedirectToAction("Cart");
        }

        private string GetCustomerId()
        {
            var customerId = HttpContext.Session.GetString("CustomerId");

            if (string.IsNullOrEmpty(customerId))
            {
                customerId = Guid.NewGuid().ToString();
                HttpContext.Session.SetString("CustomerId", customerId);
            }

            return customerId;
        }

        // GET: /Shop/Cart
        public IActionResult Cart()
        {
            var customerId = HttpContext.Session.GetString("CustomerId");

            if (string.IsNullOrEmpty(customerId))
            {
                HttpContext.Session.SetInt32("ItemCount", 0);
                return View(new List<Cart>());
            }

            var cartItems = _context.Carts
                .Include(c => c.Product)
                .Where(c => c.CustomerId == customerId)
                .ToList();

            var itemCount = cartItems.Sum(c => c.Quantity);
            HttpContext.Session.SetInt32("ItemCount", itemCount);

            return View(cartItems);
        }

        // GET: /Shop/RemoveFromCart/12
        public IActionResult RemoveFromCart(int id)
        {
            var cartItem = _context.Carts.Find(id);

            if (cartItem != null)
            {
                _context.Carts.Remove(cartItem);
                _context.SaveChanges();
            }

            return RedirectToAction("Cart");
        }

        // GET: /Shop/Checkout
        [Authorize]
        public IActionResult Checkout()
        {
            return View();
        }

        // POST: /Shop/Checkout
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Checkout([Bind("FirstName,LastName,Address,City,Province,PostalCode,Phone")] Order order)
        {
            order.OrderDate = DateTime.Now;
            order.CustomerId = User.Identity?.Name ?? "";
            order.OrderTotal = _context.Carts
                .Where(c => c.CustomerId == HttpContext.Session.GetString("CustomerId"))
                .Select(c => c.Quantity * c.Price)
                .Sum();

            HttpContext.Session.SetObject("Order", order);

            return RedirectToAction("Pay");
        }

        // GET: /Shop/Pay
        [Authorize]
        public IActionResult Pay()
        {
            var order = HttpContext.Session.GetObject<Order>("Order");

            if (order == null)
            {
                return RedirectToAction("Cart");
            }

            ViewBag.Total = order.OrderTotal;
            ViewBag.PublishableKey = _configuration.GetSection("Stripe")["PublishableKey"];

            return View();
        }

        // POST: /Shop/ProcessPayment
        [HttpPost]
        [Authorize]
        public ActionResult ProcessPayment()
        {
            var order = HttpContext.Session.GetObject<Order>("Order");

            if (order == null)
            {
                return RedirectToAction("Cart");
            }

            var orderTotal = order.OrderTotal;
            StripeConfiguration.ApiKey = _configuration.GetSection("Stripe")["SecretKey"];

            var options = new SessionCreateOptions
            {
                PaymentMethodTypes = new List<string>
                {
                    "card"
                },
                LineItems = new List<SessionLineItemOptions>
                {
                    new SessionLineItemOptions
                    {
                        Quantity = 1,
                        PriceData = new SessionLineItemPriceDataOptions
                        {
                            UnitAmount = (long?)(orderTotal * 100),
                            Currency = "cad",
                            ProductData = new SessionLineItemPriceDataProductDataOptions
                            {
                                Name = "Retro Video Game Store Purchase"
                            }
                        }
                    }
                },
                Mode = "payment",
                SuccessUrl = "https://" + Request.Host + "/Shop/SaveOrder",
                CancelUrl = "https://" + Request.Host + "/Shop/Cart"
            };

            var service = new SessionService();
            Session session = service.Create(options);

            Response.Headers.Add("Location", session.Url);
            return new StatusCodeResult(303);
        }

        // GET: /Shop/SaveOrder
        [Authorize]
        public IActionResult SaveOrder()
        {
            var order = HttpContext.Session.GetObject<Order>("Order");

            if (order == null)
            {
                return RedirectToAction("Cart");
            }

            _context.Orders.Add(order);
            _context.SaveChanges();

            var customerId = HttpContext.Session.GetString("CustomerId");

            var cartItems = _context.Carts
                .Where(c => c.CustomerId == customerId)
                .ToList();

            foreach (var item in cartItems)
            {
                var orderDetail = new OrderDetail
                {
                    OrderId = order.OrderId,
                    ProductId = item.ProductId,
                    Quantity = item.Quantity,
                    Price = item.Price
                };

                _context.OrderDetails.Add(orderDetail);
            }

            _context.SaveChanges();

            foreach (var item in cartItems)
            {
                _context.Carts.Remove(item);
            }

            _context.SaveChanges();
            HttpContext.Session.SetInt32("ItemCount", 0);

            return RedirectToAction("Details", "Orders", new { id = order.OrderId });
        }
    }
}