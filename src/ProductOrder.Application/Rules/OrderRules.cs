
using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using ProductOrder.Application.DTOs;
using ProductOrder.Domain.Enums;

namespace ProductOrder.Application.Rules;

public record NormalizedOrderItem(int ProductId, int Quantity);

public record PaymentDecision(
    PaymentStatus PaymentStatus,
    OrderStatus OrderStatus);

public static class OrderRules
{
    // 1. اعتبارسنجی درخواست
    public static void ValidateRequest(
        CreateOrderRequest request,
        string idempotencyKey)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey) ||
            idempotencyKey.Length > 100)
        {
            throw new ValidationException(
                "Invalid Idempotency-Key.");
        }

        if (request.Items == null || request.Items.Count == 0)
        {
            throw new ValidationException(
                "Order must contain at least one item.");
        }

        if (request.Items.Any(x =>
            x.ProductId <= 0 || x.Quantity <= 0))
        {
            throw new ValidationException(
                "ProductId and Quantity must be greater than zero.");
        }
    }

    // 2. تجمیع محصولات تکراری
    public static List<NormalizedOrderItem> NormalizeItems(
        CreateOrderRequest request)
    {
        return request.Items
            .GroupBy(x => x.ProductId)
            .Select(g => new NormalizedOrderItem(
                g.Key,
                g.Sum(x => x.Quantity)))
            .OrderBy(x => x.ProductId)
            .ToList();
    }

    // 3. تولید Hash
    public static string CalculateHash(
        List<NormalizedOrderItem> items)
    {
        var json = JsonSerializer.Serialize(items);

        var bytes = SHA256.HashData(
            Encoding.UTF8.GetBytes(json));

        return Convert.ToHexString(bytes);
    }

    // 4. تبدیل نتیجه پرداخت به وضعیت سفارش
    public static PaymentDecision GetPaymentDecision(
        PaymentStatus status)
    {
        return status switch
        {
            PaymentStatus.Succeeded =>
                new PaymentDecision(
                    PaymentStatus.Succeeded,
                    OrderStatus.Confirmed),

            PaymentStatus.Failed =>
                new PaymentDecision(
                    PaymentStatus.Failed,
                    OrderStatus.Pending),

            PaymentStatus.Timeout =>
                new PaymentDecision(
                    PaymentStatus.Timeout,
                    OrderStatus.PaymentUnknown),

            _ => throw new InvalidOperationException(
                "Invalid payment status.")
        };
    }
}
