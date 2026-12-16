

using ProductOrder.Domain.Enums;

public class PaymentAttempt
{
    public Guid Id { get; set; }

    public Guid OrderId { get; set; }

    public string IdempotencyKey { get; set; } = null!;

    public decimal Amount { get; set; }

    public PaymentStatus Status { get; set; }

    public DateTime CreatedAt { get; set; }
}