
using System.ComponentModel.DataAnnotations;

using ProductOrder.Application.DTOs;
using ProductOrder.Application.Rules;
using ProductOrder.Domain.Enums;

using Xunit;

namespace ProductOrder.UnitTests;

public class OrderRulesTests
{
    // Test 1: اعتبارسنجی Idempotency Key
    [Fact]
    public void ValidateRequest_WithEmptyKey_ThrowsException()
    {
        var request = new CreateOrderRequest
        {
            Items = new List<CreateOrderItemRequest>
            {
                new() { ProductId = 1, Quantity = 2 }
            }
        };

        Assert.Throws<ValidationException>(() =>
            OrderRules.ValidateRequest(request, ""));
    }

    // Test 2: اعتبارسنجی تعداد محصولات
    [Fact]
    public void ValidateRequest_WithInvalidQuantity_ThrowsException()
    {
        var request = new CreateOrderRequest
        {
            Items = new List<CreateOrderItemRequest>
            {
                new() { ProductId = 1, Quantity = 0 }
            }
        };

        Assert.Throws<ValidationException>(() =>
            OrderRules.ValidateRequest(request, "key-123"));
    }

    // Test 3: تجمیع محصولات تکراری
    [Fact]
    public void NormalizeItems_WithDuplicateProducts_AggregatesQuantity()
    {
        var request = new CreateOrderRequest
        {
            Items = new List<CreateOrderItemRequest>
            {
                new() { ProductId = 2, Quantity = 2 },
                new() { ProductId = 1, Quantity = 1 },
                new() { ProductId = 2, Quantity = 3 }
            }
        };

        var result = OrderRules.NormalizeItems(request);

        Assert.Equal(2, result.Count);

        Assert.Equal(1, result[0].ProductId);
        Assert.Equal(1, result[0].Quantity);

        Assert.Equal(2, result[1].ProductId);
        Assert.Equal(5, result[1].Quantity);
    }

    // Test 4: Hash یکسان برای درخواست‌های معادل
    [Fact]
    public void CalculateHash_WithSameItems_ReturnsSameHash()
    {
        var first = new List<NormalizedOrderItem>
        {
            new(1, 2),
            new(2, 3)
        };

        var second = new List<NormalizedOrderItem>
        {
            new(1, 2),
            new(2, 3)
        };

        var firstHash = OrderRules.CalculateHash(first);
        var secondHash = OrderRules.CalculateHash(second);

        Assert.Equal(firstHash, secondHash);
    }

    // Test 5: Hash متفاوت برای درخواست متفاوت
    [Fact]
    public void CalculateHash_WithDifferentItems_ReturnsDifferentHash()
    {
        var first = new List<NormalizedOrderItem>
        {
            new(1, 2)
        };

        var second = new List<NormalizedOrderItem>
        {
            new(1, 5)
        };

        var firstHash = OrderRules.CalculateHash(first);
        var secondHash = OrderRules.CalculateHash(second);

        Assert.NotEqual(firstHash, secondHash);
    }

    // Test 6: تبدیل وضعیت پرداخت
    [Theory]
    [InlineData(
        PaymentStatus.Succeeded,
        OrderStatus.Confirmed)]

    [InlineData(
        PaymentStatus.Failed,
        OrderStatus.Pending)]

    [InlineData(
        PaymentStatus.Timeout,
        OrderStatus.PaymentUnknown)]

    public void GetPaymentDecision_ReturnsCorrectOrderStatus(
        PaymentStatus paymentStatus,
        OrderStatus expectedOrderStatus)
    {
        var result = OrderRules.GetPaymentDecision(paymentStatus);

        Assert.Equal(paymentStatus, result.PaymentStatus);
        Assert.Equal(expectedOrderStatus, result.OrderStatus);
    }
}
