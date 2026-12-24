using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SportZone.Api.Data;
using SportZone.Api.Models;

namespace SportZone.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class CartController : ControllerBase
{
    private readonly AppDbContext _db;

    public CartController(AppDbContext db) => _db = db;

    public record AddCartItemRequest(int ProductId, int Quantity = 1);
    public record UpdateCartItemRequest(int Quantity);

    public record CartItemResponse(
        int Id,
        int ProductId,
        string Name,
        string Category,
        decimal Price,
        string Image,
        int StockQuantity,
        int Quantity
    );

    private bool TryGetUserId(out int userId)
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(raw, out userId);
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<CartItemResponse>>> GetCart()
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var items = await _db.CartItems
            .AsNoTracking()
            .Where(ci => ci.UserId == userId)
            .Include(ci => ci.Product)
                .ThenInclude(p => p.Category)
            .OrderBy(ci => ci.AddedAt)
            .Select(ci => new CartItemResponse(
                ci.Id,
                ci.ProductId,
                ci.Product.Name,
                ci.Product.Category.Name,
                ci.Product.Price,
                ci.Product.ImageUrl ?? string.Empty,
                ci.Product.StockQuantity,
                ci.Quantity
            ))
            .ToListAsync();

        return Ok(items);
    }

    [HttpPost]
    public async Task<IActionResult> AddItem([FromBody] AddCartItemRequest request)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        if (request.Quantity <= 0)
            return BadRequest(new { message = "Quantity must be greater than zero." });

        var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == request.ProductId);
        if (product is null)
            return NotFound(new { message = "Product not found." });

        if (product.StockQuantity <= 0)
            return BadRequest(new { message = "Product is out of stock." });

        var existing = await _db.CartItems
            .FirstOrDefaultAsync(ci => ci.UserId == userId && ci.ProductId == request.ProductId);

        if (existing is not null)
        {
            existing.Quantity = Math.Min(product.StockQuantity, existing.Quantity + request.Quantity);
        }
        else
        {
            _db.CartItems.Add(new CartItem
            {
                UserId = userId,
                ProductId = request.ProductId,
                Quantity = Math.Min(product.StockQuantity, request.Quantity),
                AddedAt = DateTime.UtcNow
            });
        }

        await _db.SaveChangesAsync();
        return Ok(new { message = "Cart updated." });
    }

    [HttpPut("{productId:int}")]
    public async Task<IActionResult> UpdateQuantity(int productId, [FromBody] UpdateCartItemRequest request)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var existing = await _db.CartItems
            .Include(ci => ci.Product)
            .FirstOrDefaultAsync(ci => ci.UserId == userId && ci.ProductId == productId);

        if (existing is null)
            return NotFound(new { message = "Cart item not found." });

        if (request.Quantity <= 0)
        {
            _db.CartItems.Remove(existing);
        }
        else
        {
            if (request.Quantity > existing.Product.StockQuantity)
                return BadRequest(new { message = $"Only {existing.Product.StockQuantity} left in stock." });

            existing.Quantity = request.Quantity;
        }

        await _db.SaveChangesAsync();
        return Ok(new { message = "Cart updated." });
    }

    [HttpDelete("{productId:int}")]
    public async Task<IActionResult> RemoveItem(int productId)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var existing = await _db.CartItems
            .FirstOrDefaultAsync(ci => ci.UserId == userId && ci.ProductId == productId);

        if (existing is null)
            return NotFound();

        _db.CartItems.Remove(existing);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete]
    public async Task<IActionResult> ClearCart()
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized();

        var items = await _db.CartItems
            .Where(ci => ci.UserId == userId)
            .ToListAsync();

        if (items.Count > 0)
        {
            _db.CartItems.RemoveRange(items);
            await _db.SaveChangesAsync();
        }

        return NoContent();
    }
}
