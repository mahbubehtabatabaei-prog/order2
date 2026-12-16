namespace ProductOrder.Domain.Enums;

public enum OrderStatus
{
    Pending = 1,
    Processing = 2,
    Confirmed = 3,
    Cancelled = 4,
    PaymentUnknown = 5
}
