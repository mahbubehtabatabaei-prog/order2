public class PaymentUnknownException : Exception
{
    public PaymentUnknownException(string? message)
        : base(message ?? "Payment result is unknown.")
    {
    }
}