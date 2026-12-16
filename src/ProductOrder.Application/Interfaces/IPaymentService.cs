public interface IPaymentService
{
    Task<PaymentResult> PayAsync(
        string IdempotencyKey,
        Guid orderId,
        decimal amount,
        CancellationToken cancellationToken);

    Task<PaymentResult> GetStatusAsync(
       string idempotencyKey,
       CancellationToken cancellationToken);
}