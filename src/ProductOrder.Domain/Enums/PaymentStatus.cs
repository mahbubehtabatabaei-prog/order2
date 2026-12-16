namespace ProductOrder.Domain.Enums;

public enum PaymentStatus
{
    Processing = 1,
    Succeeded = 2,
    Failed = 3,
    Timeout = 4
}