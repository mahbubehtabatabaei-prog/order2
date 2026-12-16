

using Azure.Core;
using ProductOrder.Domain.Enums;

public class FakePaymentService : IPaymentService
{
    public async Task<PaymentResult> GetStatusAsync(string idempotencyKey, CancellationToken cancellationToken)
    {
        await Task.Delay(1000, cancellationToken);

        // The same key always produces the same simulated result; this is not a real inquiry.
        var hash = System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(idempotencyKey));

        return (hash[0] % 3) switch
        {
            0 => new PaymentResult(PaymentStatus.Succeeded),
            1 => new PaymentResult(PaymentStatus.Failed, "Payment was declined."),
            _ => new PaymentResult(PaymentStatus.Timeout, "Payment result is still unknown.")
        };
    }

    public async Task<PaymentResult> PayAsync(
        string IdempotencyKey,
        Guid orderId,
        decimal amount,
        CancellationToken cancellationToken)
    {
        await Task.Delay(1000, cancellationToken);

    //    request.Headers.Add(
    //    "Idempotency-Key",
    //     idempotencyKey);

        // شبیه‌سازی نتیجه پرداخت
        var result = Random.Shared.Next(1, 4);

        return result switch
        {
            1 => new PaymentResult(PaymentStatus.Succeeded),

            2 => new PaymentResult(
                PaymentStatus.Failed,
                "Payment was declined."),

            3 => new PaymentResult(
                PaymentStatus.Timeout,
                "Payment service timeout."),

            _ => new PaymentResult(PaymentStatus.Failed)
        };
    }
}