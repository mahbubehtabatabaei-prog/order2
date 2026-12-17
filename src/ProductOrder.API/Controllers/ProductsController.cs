using ProductOrder.Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;
using ProductOrder.Application.DTOs;
using ProductOrder.Application.Products;

namespace ProductOrder.API.Controllers;

[ApiController]
[Route("products")]
public sealed class ProductsController(ProductService products, ILogger<ProductsController> logger) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<ApiResponse<ProductDto>>> Create([FromBody] CreateProductRequest request, CancellationToken cancellationToken)
    {

        var product = await products.CreateAsync(request, cancellationToken);

        return StatusCode(201, new ApiResponse<ProductDto>
        {
            Success = true,
            Message = "محصول با موفقیت ایجاد شد",
            Data = product
        });
    }


    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<ProductDto>>>> GetAll(
    CancellationToken cancellationToken)
    {
        var productsList = await products.GetAllAsync(cancellationToken);

        return Ok(new ApiResponse<List<ProductDto>>
        {
            Success = true,
            Message = "لیست محصولات با موفقیت دریافت شد",
            Data = productsList.ToList()
        });
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ApiResponse<ProductDto>>> GetById(
    int id,
    CancellationToken cancellationToken)
    {
        var product = await products.GetByIdAsync(id, cancellationToken);

        if (product is null)
        {
            throw new NotFoundException("Product not found.");
        }

        return Ok(new ApiResponse<ProductDto>
        {
            Success = true,
            Message = "محصول با موفقیت دریافت شد",
            Data = product
        });
    }
}
