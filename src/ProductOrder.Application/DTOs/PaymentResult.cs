//public enum PaymentStatus
//{
//    Success,
//    Failed,
//    Timeout,

//}

using ProductOrder.Domain.Enums;

public record PaymentResult(
    PaymentStatus Status,
    string? Message = null);