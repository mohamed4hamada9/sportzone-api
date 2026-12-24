using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SportZone.Api.Data;
using SportZone.Api.Models;

namespace SportZone.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class OrdersController : ControllerBase
{
    private readonly AppDbContext _db;

    public OrdersController(AppDbContext db)
    {
        _db = db;
    }

    private static readonly HashSet<string> AllowedPaymentMethods =
        new(StringComparer.OrdinalIgnoreCase) { "cash", "card", "wallet" };

    public record OrderItemDto(int ProductId, int Quantity);

    public record CreateOrderRequest(
        string FullName,
        string Email,
        string Phone,
        string Address,
        string City,
        string? PostalCode,
        string? Notes,
        string? PaymentMethod,
        List<OrderItemDto> Items
    );

    public record OrderItemResponse(
        int Id,
        int ProductId,
        int Quantity,
        decimal UnitPrice
    );

    public record OrderDetailsResponse(
        int Id,
        int? UserId,
        string FullName,
        string Email,
        string Phone,
        string Address,
        string City,
        string? PostalCode,
        string? Notes,
        string PaymentMethod,
        decimal TotalAmount,
        DateTime CreatedAtUtc,
        List<OrderItemResponse> Items
    );

    public record GuestOrderSummaryResponse(
        int Id,
        string City,
        string PaymentMethod,
        decimal TotalAmount,
        DateTime CreatedAtUtc,
        List<OrderItemResponse> Items
    );

    [HttpPost]
    [AllowAnonymous]
    public async Task<IActionResult> CreateOrder([FromBody] CreateOrderRequest request)
    {
        int? userId = null;
        var isAuthenticated = User.Identity?.IsAuthenticated == true;

        if (isAuthenticated)
        {
            var userIdRaw = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userIdRaw, out var parsedUserId))
                return Unauthorized();

            userId = parsedUserId;
        }

        if (request.Items is null || request.Items.Count == 0)
            return BadRequest(new { message = "Cart is empty." });

        if (request.Items.Any(i => i.Quantity <= 0))
            return BadRequest(new { message = "Quantity must be greater than zero." });

        var paymentMethod = string.IsNullOrWhiteSpace(request.PaymentMethod)
            ? "cash"
            : request.PaymentMethod.Trim().ToLowerInvariant();

        if (!AllowedPaymentMethods.Contains(paymentMethod))
            return BadRequest(new { message = "Invalid payment method." });

        var productIds = request.Items.Select(i => i.ProductId).Distinct().ToList();
        var products = await _db.Products
            .Where(p => productIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id);

        foreach (var item in request.Items)
        {
            if (!products.TryGetValue(item.ProductId, out var product))
                return BadRequest(new { message = $"Product {item.ProductId} not found." });

            if (product.StockQuantity < item.Quantity)
                return BadRequest(new { message = $"Insufficient stock for {product.Name}." });
        }

        string? plainTrackingToken = null;
        string? trackingTokenHash = null;

        if (userId is null)
        {
            plainTrackingToken = GenerateTrackingToken();
            trackingTokenHash = ComputeSha256Hex(plainTrackingToken);
        }

        await using var transaction = await _db.Database.BeginTransactionAsync();

        var order = new Order
        {
            UserId = userId,
            TrackingTokenHash = trackingTokenHash,
            FullName = request.FullName.Trim(),
            Email = request.Email.Trim(),
            Phone = request.Phone.Trim(),
            Address = request.Address.Trim(),
            City = request.City.Trim(),
            PostalCode = request.PostalCode?.Trim(),
            Notes = request.Notes?.Trim(),
            PaymentMethod = paymentMethod,
            CreatedAtUtc = DateTime.UtcNow,
            Items = new List<OrderItem>()
        };

        decimal totalAmount = 0m;

        foreach (var item in request.Items)
        {
            var product = products[item.ProductId];
            product.StockQuantity -= item.Quantity;

            var lineTotal = product.Price * item.Quantity;
            totalAmount += lineTotal;

            order.Items.Add(new OrderItem
            {
                ProductId = product.Id,
                Quantity = item.Quantity,
                UnitPrice = product.Price
            });
        }

        order.TotalAmount = totalAmount;

        _db.Orders.Add(order);

        if (userId is not null)
        {
            var userCartItems = await _db.CartItems
                .Where(ci => ci.UserId == userId.Value)
                .ToListAsync();
            if (userCartItems.Count > 0)
                _db.CartItems.RemoveRange(userCartItems);
        }

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        return CreatedAtAction(nameof(GetOrderById), new { id = order.Id }, new
        {
            orderId = order.Id,
            userId = order.UserId,
            trackingToken = plainTrackingToken,
            paymentMethod = order.PaymentMethod,
            totalAmount = order.TotalAmount,
            createdAtUtc = order.CreatedAtUtc,
            itemsCount = order.Items.Count
        });
    }

    [HttpGet]
    public async Task<IActionResult> GetMyOrders()
    {
        var userIdRaw = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(userIdRaw, out var userId))
            return Unauthorized();

        var isAdmin = User.IsInRole("Admin");

        var query = _db.Orders
            .AsNoTracking()
            .AsQueryable();

        if (!isAdmin)
            query = query.Where(o => o.UserId == userId);

        var orders = await query
            .OrderByDescending(o => o.CreatedAtUtc)
            .Select(o => new OrderDetailsResponse(
                o.Id,
                o.UserId,
                o.FullName,
                o.Email,
                o.Phone,
                o.Address,
                o.City,
                o.PostalCode,
                o.Notes,
                o.PaymentMethod,
                o.TotalAmount,
                o.CreatedAtUtc,
                o.Items.Select(i => new OrderItemResponse(
                    i.Id,
                    i.ProductId,
                    i.Quantity,
                    i.UnitPrice
                )).ToList()
            ))
            .ToListAsync();

        return Ok(orders);
    }

    [HttpGet("{id:int}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetOrderById(
        int id,
        [FromHeader(Name = "X-Order-Token")] string? orderToken)
    {
        var order = await _db.Orders
            .AsNoTracking()
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == id);

        if (order is null)
            return NotFound();

        var isAuthenticated = User.Identity?.IsAuthenticated == true;
        var isAdmin = isAuthenticated && User.IsInRole("Admin");

        if (isAdmin)
            return Ok(ToDetailsResponse(order));

        if (isAuthenticated)
        {
            var userIdRaw = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userIdRaw, out var userId))
                return Unauthorized();

            if (order.UserId == userId)
                return Ok(ToDetailsResponse(order));

            return Forbid();
        }

        if (order.UserId is null &&
            !string.IsNullOrWhiteSpace(orderToken) &&
            !string.IsNullOrWhiteSpace(order.TrackingTokenHash))
        {
            var providedHash = ComputeSha256Hex(orderToken.Trim());
            var expectedBytes = Encoding.UTF8.GetBytes(order.TrackingTokenHash);
            var providedBytes = Encoding.UTF8.GetBytes(providedHash);

            if (expectedBytes.Length == providedBytes.Length &&
                CryptographicOperations.FixedTimeEquals(expectedBytes, providedBytes))
            {
                return Ok(ToGuestSummaryResponse(order));
            }
        }

        return Unauthorized();
    }

    private static OrderDetailsResponse ToDetailsResponse(Order order) => new(
        order.Id,
        order.UserId,
        order.FullName,
        order.Email,
        order.Phone,
        order.Address,
        order.City,
        order.PostalCode,
        order.Notes,
        order.PaymentMethod,
        order.TotalAmount,
        order.CreatedAtUtc,
        order.Items.Select(i => new OrderItemResponse(
            i.Id,
            i.ProductId,
            i.Quantity,
            i.UnitPrice
        )).ToList()
    );

    private static GuestOrderSummaryResponse ToGuestSummaryResponse(Order order) => new(
        order.Id,
        order.City,
        order.PaymentMethod,
        order.TotalAmount,
        order.CreatedAtUtc,
        order.Items.Select(i => new OrderItemResponse(
            i.Id,
            i.ProductId,
            i.Quantity,
            i.UnitPrice
        )).ToList()
    );

    private static string GenerateTrackingToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static string ComputeSha256Hex(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}