public class PaymentFailedException : Exception
{
    public PaymentFailedException(string? message)
        : base(message ?? "Payment failed.")
    {
    }
}