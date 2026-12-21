namespace SportZone.Api.DTOs;

public record ProductDto(
    int Id,
    string Name,
    string Category,
    decimal Price,
    string Image,
    string Description,
    int StockQuantity
);