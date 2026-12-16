using ProductOrder.Application.DTOs;
using ProductOrder.Application.Interfaces;
using ProductOrder.Domain.Entities;

namespace ProductOrder.Application.Products;

public  class ProductService(IProductRepository repository)
{
    public async Task<ProductDto> CreateAsync(CreateProductRequest request, CancellationToken cancellationToken)
    {
        var product = new Product { Name = request.Name!.Trim(), Price = request.Price!.Value, Stock = request.Stock!.Value };

        return Map(await repository.AddAsync(product, cancellationToken));
    }

    public async Task<List<ProductDto>> GetAllAsync(CancellationToken cancellationToken)
    {
        var products = await repository.GetAllAsync(cancellationToken);

        return products.Select(Map).ToList();
    }

    public async Task<ProductDto?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        var product = await repository.GetByIdAsync(id, cancellationToken);
        return product is null ? null : Map(product);
    }

    private static ProductDto Map(Product product)
    {
        return new ProductDto(
            product.Id,
            product.Name,
            product.Price,
            product.Stock
        );
    }
}
