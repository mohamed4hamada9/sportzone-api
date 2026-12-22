using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SportZone.Api.Data;
using SportZone.Api.DTOs;

namespace SportZone.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProductsController : ControllerBase
{
    private readonly AppDbContext _db;

    public ProductsController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<IEnumerable<ProductDto>>> GetAll(
        [FromQuery] string? search,
        [FromQuery] string? category,
        [FromQuery] string? sort)
    {
        var query = _db.Products
            .Include(p => p.Category)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(p => p.Name.Contains(search));

        if (!string.IsNullOrWhiteSpace(category) && category != "All")
            query = query.Where(p => p.Category.Name == category);

        query = sort switch
        {
            "low" => query.OrderBy(p => p.Price),
            "high" => query.OrderByDescending(p => p.Price),
            _ => query.OrderBy(p => p.Id)
        };

        var items = await query
            .Select(p => new ProductDto(
                p.Id,
                p.Name,
                p.Category.Name,
                p.Price,
                p.ImageUrl ?? string.Empty,
                p.Description ?? string.Empty,
                p.StockQuantity
            ))
            .ToListAsync();

        return Ok(items);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ProductDto>> GetById(int id)
    {
        var item = await _db.Products
            .Include(p => p.Category)
            .Where(p => p.Id == id)
            .Select(p => new ProductDto(
                p.Id,
                p.Name,
                p.Category.Name,
                p.Price,
                p.ImageUrl ?? string.Empty,
                p.Description ?? string.Empty,
                p.StockQuantity
            ))
            .FirstOrDefaultAsync();

        if (item is null)
            return NotFound();

        return Ok(item);
    }
}