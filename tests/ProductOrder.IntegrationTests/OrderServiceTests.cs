using Microsoft.EntityFrameworkCore;
using ProductOrder.Application.DTOs;
using ProductOrder.Domain.Entities;
using ProductOrder.Domain.Enums;
using ProductOrder.Infrastructure.Persistence;

namespace ProductOrder.IntegrationTests;

public class OrderServiceTests
{
    private static AppDbContext CreateDbContext()
    {
        var connection = Environment.GetEnvironmentVariable("PRODUCT_ORDER_TEST_CONNECTION")
            ?? throw new InvalidOperationException("Set PRODUCT_ORDER_TEST_CONNECTION to a dedicated test database connection string.");
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connection).Options;
        return new AppDbContext(options);
    }

    private static async Task<int> CreateProductAsync(int stock)
    {
        await using var db = CreateDbContext();
        await db.Database.MigrateAsync();
        var product = new Product { Name = $"Test product {Guid.NewGuid():N}", Price = 100m, Stock = stock };
        db.Products.Add(product);
        await db.SaveChangesAsync();
        return product.Id;
    }

    private static CreateOrderRequest Request(int productId, int quantity) => new()
    {
        Items = new List<CreateOrderItemRequest> { new() { ProductId = productId, Quantity = quantity } }
    };

    [Fact]
    public async Task CreateOrder_WithStock_CreatesOrderAndReducesStock()
    {
        var productId = await CreateProductAsync(5);
        await using var db = CreateDbContext();
        var result = await new OrderService(db, new SuccessfulPaymentService())
            .CreateAsync(Request(productId, 2), Guid.NewGuid().ToString(), CancellationToken.None);

        Assert.False(result.IsReplay);
        Assert.Equal(OrderStatus.Pending, result.Order.Status);
        Assert.Equal(2, Assert.Single(result.Order.Items).Quantity);
        await using var check = CreateDbContext();
        Assert.Equal(3, (await check.Products.AsNoTracking().SingleAsync(p => p.Id == productId)).Stock);
        Assert.True(await check.Orders.AnyAsync(o => o.Id == result.Order.Id));
    }

    [Fact]
    public async Task CreateOrder_WithSameKey_ReturnsSameOrderWithoutReducingStockAgain()
    {
        var productId = await CreateProductAsync(5);
        var request = Request(productId, 2);
        var key = Guid.NewGuid().ToString();
        await using var firstDb = CreateDbContext();
        var first = await new OrderService(firstDb, new SuccessfulPaymentService()).CreateAsync(request, key, CancellationToken.None);
        await using var secondDb = CreateDbContext();
        var second = await new OrderService(secondDb, new SuccessfulPaymentService()).CreateAsync(request, key, CancellationToken.None);

        Assert.False(first.IsReplay);
        Assert.True(second.IsReplay);
        Assert.Equal(first.Order.Id, second.Order.Id);
        await using var check = CreateDbContext();
        Assert.Equal(3, (await check.Products.AsNoTracking().SingleAsync(p => p.Id == productId)).Stock);
        Assert.Equal(1, await check.IdempotencyRecords.CountAsync(r => r.Key == key));
    }

    [Fact]
    public async Task ConfirmOrder_WhenPaymentSucceeds_ConfirmsOrder()
    {
        var productId = await CreateProductAsync(5);
        await using var createDb = CreateDbContext();
        var created = await new OrderService(createDb, new SuccessfulPaymentService())
            .CreateAsync(Request(productId, 1), Guid.NewGuid().ToString(), CancellationToken.None);
        await using var confirmDb = CreateDbContext();
        var payment = new SuccessfulPaymentService();
        var result = await new OrderService(confirmDb, payment).ConfirmAsync(created.Order.Id, CancellationToken.None);

        Assert.Equal(OrderStatus.Confirmed, result.Status);
        Assert.Equal(1, payment.CallCount);
        await using var check = CreateDbContext();
        Assert.Equal(OrderStatus.Confirmed, (await check.Orders.AsNoTracking().SingleAsync(o => o.Id == created.Order.Id)).Status);
        Assert.Equal(PaymentStatus.Succeeded, (await check.PaymentAttempts.AsNoTracking().SingleAsync(p => p.OrderId == created.Order.Id)).Status);
    }

    private sealed class SuccessfulPaymentService : IPaymentService
    {
        public int CallCount { get; private set; }

        public Task<PaymentResult> GetStatusAsync(string idempotencyKey, CancellationToken cancellationToken)
        {
            throw new NotImplementedException();
        }

        public Task<PaymentResult> PayAsync(string idempotencyKey, Guid orderId, decimal amount, CancellationToken cancellationToken)
        {
            CallCount++;
            return Task.FromResult(new PaymentResult(PaymentStatus.Succeeded));
        }
    }
}
