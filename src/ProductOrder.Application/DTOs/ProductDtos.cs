using System.ComponentModel.DataAnnotations;

namespace ProductOrder.Application.DTOs;

public sealed record CreateProductRequest(
    [param: Required(ErrorMessage = "نام محصول الزامی است.")]
    [param: StringLength(200, ErrorMessage = "نام محصول نباید بیشتر از ۲۰۰ کاراکتر باشد.")]
    string? Name,
    [param: Required(ErrorMessage = "قیمت الزامی است.")]
    [param: Range(typeof(decimal), "0.01", "9999999999999999.99", ErrorMessage = "قیمت باید بین ۰٫۰۱ و ۹۹۹۹۹۹۹۹۹۹۹۹۹۹۹۹٫۹۹ باشد.")]
    decimal? Price,
    [param: Required(ErrorMessage = "موجودی الزامی است.")]
    [param: Range(0, int.MaxValue, ErrorMessage = "موجودی نمی‌تواند منفی باشد.")]
    int? Stock);

public sealed record ProductDto(int Id, string Name, decimal Price, int Stock);

public class CreateOrderRequest
{
    [Required(ErrorMessage = "اقلام سفارش الزامی است.")]
    [MinLength(1, ErrorMessage = "سفارش باید حداقل یک قلم داشته باشد.")]
    public List<CreateOrderItemRequest> Items { get; set; } = new();
}

public class CreateOrderItemRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "شناسه محصول معتبر نیست.")]
    public int ProductId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "تعداد باید حداقل یک باشد.")]
    public int Quantity { get; set; }
}
