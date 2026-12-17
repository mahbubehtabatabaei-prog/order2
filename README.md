در ConfirmAsync ابتدا وضعیت سفارش به Processing تغییر می‌کند و سپس درخواست پرداخت ارسال می‌شود.
راهکار آینده:

یک Background Service طراحی کنی که سفارش‌های Processing قدیمی را شناسایی کند و وضعیت پرداخت آن‌ها را از Payment Provider استعلام بگیرد.


2-Retry Policy
3-Circuit Breaker
4-Rate Limiting