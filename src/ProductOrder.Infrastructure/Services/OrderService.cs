using Microsoft.EntityFrameworkCore;
using ProductOrder.Application.DTOs;
using ProductOrder.Application.Interfaces;
using ProductOrder.Domain.Entities;
using ProductOrder.Domain.Enums;
using ProductOrder.Domain.Exceptions;
using ProductOrder.Infrastructure.Persistence;
using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ProductOrder.Application.Rules;
public class OrderService : IOrderService
{
    private readonly AppDbContext _db;
    private readonly IPaymentService _paymentService;

    public OrderService(
       AppDbContext db,
       IPaymentService paymentService)
    {
        _db = db;
        _paymentService = paymentService;
    }

    public async Task<OrderResponse> CancelAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        await using var transaction =
            await _db.Database.BeginTransactionAsync(cancellationToken);

        var affectedRows = await _db.Orders
            .Where(x => x.Id == id && x.Status == OrderStatus.Pending)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(x => x.Status, OrderStatus.Cancelled),
                cancellationToken);

        if (affectedRows == 0)
        {
            var currentStatus = await _db.Orders
                .AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => (OrderStatus?)x.Status)
                .FirstOrDefaultAsync(cancellationToken);

            if (currentStatus is null)
                throw new NotFoundException("Order not found.");

            throw new ConflictException(
                $"Order cannot be cancelled. Current status: {currentStatus}");
        }

        var items = await _db.OrderItems
            .AsNoTracking()
            .Where(x => x.OrderId == id)
            .OrderBy(x => x.ProductId)
            .ToListAsync(cancellationToken);

        foreach (var item in items)
        {
            var updatedProducts = await _db.Products
                .Where(x => x.Id == item.ProductId)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(
                        x => x.Stock,
                        x => x.Stock + item.Quantity),
                    cancellationToken);

            if (updatedProducts == 0)
                throw new NotFoundException($"Product {item.ProductId} not found.");
        }

        await transaction.CommitAsync(cancellationToken);

        return (await GetByIdAsync(id, cancellationToken))!;
    }
    public async Task<OrderResponse> ConfirmAsync(
    Guid id,
    CancellationToken cancellationToken)
    {
        // 1. ?????? ?????
        var order = await _db.Orders
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.Id == id,
                cancellationToken);

        if (order is null)
            throw new NotFoundException("Order not found.");

        if (order.Status == OrderStatus.Confirmed)
            throw new ConflictException("Order is already confirmed.");

        if (order.Status == OrderStatus.PaymentUnknown)
            return await ResolveUnknownPaymentAsync(order.Id, cancellationToken);

        if (order.Status != OrderStatus.Pending)
            throw new ConflictException(
                $"Order cannot be confirmed. Current status: {order.Status}");

        // 2. ????? ????? ????? ? ??? PaymentAttempt ?? ?? ??????
       // اگر فقط وضعیت پرداخت را در جدول Orders نگه داریم، تاریخچه تلاش‌های پرداخت را از دست می‌دهیم.
        var attempt = new PaymentAttempt
        {
            Id = Guid.NewGuid(),
            OrderId = order.Id,
            IdempotencyKey = Guid.NewGuid().ToString("N"),
            Amount = order.TotalAmount,
            Status = PaymentStatus.Processing,
            CreatedAt = DateTime.UtcNow
        };

        await using (var transaction =
            await _db.Database.BeginTransactionAsync(cancellationToken))
        {
            var affectedRows = await _db.Orders
                .Where(x =>
                    x.Id == id &&
                    x.Status == OrderStatus.Pending)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(
                        x => x.Status,
                        OrderStatus.Processing),
                    cancellationToken);

            if (affectedRows == 0)
                throw new ConflictException(
                    "Order is being processed or its status has changed.");

            _db.PaymentAttempts.Add(attempt);

            await _db.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);
        }

        // 3. ????? ??????? ??????
        PaymentResult paymentResult;

        try
        {
            paymentResult = await _paymentService.PayAsync(
                attempt.IdempotencyKey,
                order.Id,
                attempt.Amount,
                cancellationToken);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
           // چون Token اصلی لغو شده است و اگر برای ذخیره وضعیت از همان Token استفاده کنیم، احتمال دارد عملیات ذخیره وضعیت نیز لغو شود.
             //   پس برای ثبت نتیجه نامشخص، از Token مستقل استفاده می‌کنیم.  
            // ??????? ??? ???? ????? ?????? ???? ??? ?????? ????.
            await UpdatePaymentResultAsync(
                attempt.Id,
                id,
                PaymentStatus.Timeout,
                OrderStatus.PaymentUnknown,
                CancellationToken.None);

            throw;
        }
        catch (OperationCanceledException)
        {
           // ر اینجا Timeout از سمت خود HttpClient یا سرویس پرداخت رخ داده است، نه لزوماً لغو درخواست توسط کاربر.
            paymentResult = new PaymentResult(
                PaymentStatus.Timeout,
                "Payment result is unknown.");
        }
        catch (TimeoutException)
        {
           // اگر سرویس پرداخت TimeoutException بدهد، نتیجه را نامشخص در نظر می‌گیریم.
            paymentResult = new PaymentResult(
                PaymentStatus.Timeout,
                "Payment request timed out.");
        }
        catch (HttpRequestException)
        {
            //اگر سرویس پرداخت در دسترس نباشد یا ارتباط HTTP دچار مشکل شود، نتیجه را Timeout در نظر می‌گیریم.
            paymentResult = new PaymentResult(
                PaymentStatus.Timeout,
                "Payment service is unavailable.");
        }

        // 4. ????? ????? ????? ????? ? ??????
        return await HandlePaymentResultAsync(attempt.Id, id, paymentResult, cancellationToken);
    }

    private async Task<OrderResponse> ResolveUnknownPaymentAsync(Guid orderId, CancellationToken cancellationToken)
    {
        //در این شرایط دو احتمال وجود دارد:
        //1.بانک پول را دریافت کرده ولی پاسخ به ما نرسیده است.
        //2.بانک اصلاً پرداخت را انجام نداده است.
        // پیدا کردن آخرین تلاش پرداخت
        var previousAttempt = await _db.PaymentAttempts
            .AsNoTracking()
            .Where(x => x.OrderId == orderId)
            .OrderByDescending(x => x.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (previousAttempt is null)
            throw new InvalidOperationException(
                "Payment attempt not found.");

        // استعلام وضعیت پرداخت قبلی
        var statusResult = await _paymentService.GetStatusAsync(
            previousAttempt.IdempotencyKey,
            cancellationToken);

        switch (statusResult.Status)
        {
            case PaymentStatus.Succeeded:

                await UpdatePaymentResultAsync(
                    previousAttempt.Id,
                    orderId,
                    PaymentStatus.Succeeded,
                    OrderStatus.Confirmed,
                    cancellationToken);

                return await GetByIdAsync(
                    orderId,
                    cancellationToken);

            case PaymentStatus.Failed:

                await UpdatePaymentResultAsync(
                    previousAttempt.Id,
                    orderId,
                    PaymentStatus.Failed,
                    OrderStatus.Pending,
                    cancellationToken);

                throw new PaymentFailedException(
                    statusResult.Message);

            case PaymentStatus.Timeout:

                throw new PaymentUnknownException(
                    "Payment result is still unknown.");

            default:

                throw new InvalidOperationException(
                    "Invalid payment status.");
        }
        }

    private async Task<OrderResponse> HandlePaymentResultAsync(
        Guid attemptId,
        Guid id,
        PaymentResult paymentResult,
        CancellationToken cancellationToken)
    {
        PaymentStatus paymentStatus;
        OrderStatus orderStatus;

        switch (paymentResult.Status)
        {
            case PaymentStatus.Succeeded:
                paymentStatus = PaymentStatus.Succeeded;
                orderStatus = OrderStatus.Confirmed;
                break;

            case PaymentStatus.Failed:
                paymentStatus = PaymentStatus.Failed;
                orderStatus = OrderStatus.Pending;
                break;

            case PaymentStatus.Timeout:
                paymentStatus = PaymentStatus.Timeout;
                orderStatus = OrderStatus.PaymentUnknown;
                break;

            default:
                throw new InvalidOperationException("Invalid payment result.");
        }

        // 5. ????? ????? ?????? ? ????? ?????
        await UpdatePaymentResultAsync(
            attemptId,
            id,
            paymentStatus,
            orderStatus,
            cancellationToken);

        // 6. ?????? ????
        if (paymentStatus == PaymentStatus.Failed)
            throw new PaymentFailedException(paymentResult.Message);

        if (paymentStatus == PaymentStatus.Timeout)
            throw new PaymentUnknownException(paymentResult.Message);

        return await GetByIdAsync(id, cancellationToken);

    }



    public async Task<OrderResponse?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var order = await _db.Orders
            .AsNoTracking()
            .Include(x => x.OrderItems)
            .FirstOrDefaultAsync(
                x => x.Id == id,
                cancellationToken);

        if (order is null)
            return null;

        return new OrderResponse
        {
            Id = order.Id,
            Status = order.Status,
            TotalAmount = order.TotalAmount,
            CreatedAt = order.CreatedAt,
            Items = order.OrderItems.Select(x => new OrderItemResponse
            {
                ProductId = x.ProductId,
                Quantity = x.Quantity,
                UnitPrice = x.UnitPrice
            }).ToList()
        };
    }

    public async Task<CreateOrderResult> CreateAsync(
        CreateOrderRequest request,
        string idempotencyKey,
        CancellationToken cancellationToken)
    {
        ValidateRequest(request, idempotencyKey);

        // ????? ??????? ??????
        var items = request.Items
            .GroupBy(x => x.ProductId)
            .Select(g => new
            {
                ProductId = g.Key,
                Quantity = g.Sum(x => x.Quantity)
            })
            .OrderBy(x => x.ProductId)
            .ToList();

        var requestHash = CalculateHash(items);

        // ????? Idempotency
        var existing = await _db.IdempotencyRecords
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.Key == idempotencyKey,
                cancellationToken);

        if (existing != null)
        {
            return await GetReplayResultAsync(
                existing,
                requestHash,
                cancellationToken);
        }

        var orderId = Guid.NewGuid();

        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                cancellationToken);

        try
        {
            // فقط یک درخواست همزمان می‌تواند وضعیت Pending را تغییر دهد
            var idempotencyRecord = new IdempotencyRecord
            {
                Key = idempotencyKey,
                RequestHash = requestHash,
                CreatedAt = DateTime.UtcNow
            };

            _db.IdempotencyRecords.Add(idempotencyRecord);

            await _db.SaveChangesAsync(cancellationToken);

            var orderItems = new List<OrderItem>();
            decimal totalAmount = 0;

            // ?????? ??????? ?? ????? Id
            // ???? ???? ?????? Deadlock
            foreach (var item in items)
            {
                var product = await _db.Products
                    .AsNoTracking()
                    .Where(x => x.Id == item.ProductId)
                    .Select(x => new
                    {
                        x.Id,
                        x.Price
                    })
                    .FirstOrDefaultAsync(cancellationToken);

                if (product == null)
                {
                    throw new NotFoundException(
                        $"Product {item.ProductId} not found.");
                }

                // ???? ????? ??????
                var affectedRows = await _db.Products
                    .Where(x =>
                        x.Id == item.ProductId &&
                        x.Stock >= item.Quantity)
                    .ExecuteUpdateAsync(setters =>
                        setters.SetProperty(
                            x => x.Stock,
                            x => x.Stock - item.Quantity),
                        cancellationToken);

                if (affectedRows == 0)
                {
                    throw new ConflictException(
                        $"Insufficient stock for product {item.ProductId}.");
                }

                orderItems.Add(new OrderItem
                {
                    OrderId = orderId,
                    ProductId = product.Id,
                    Quantity = item.Quantity,
                    UnitPrice = product.Price
                });

                totalAmount += product.Price * item.Quantity;
            }

            var order = new Order
            {
                Id = orderId,
                Status = OrderStatus.Pending,
                TotalAmount = totalAmount,
                CreatedAt = DateTime.UtcNow,
                OrderItems = orderItems
            };

            _db.Orders.Add(order);
            await _db.SaveChangesAsync(cancellationToken);

            idempotencyRecord.OrderId = order.Id;
            await _db.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            return new CreateOrderResult(
                MapToResponse(order),
                false);
        }
        catch (DbUpdateException ex)
                  when (IsIdempotencyUniqueViolation(ex))
        {
            await transaction.RollbackAsync(CancellationToken.None);
            await transaction.DisposeAsync();

            var existingRecord = await _db.IdempotencyRecords
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.Key == idempotencyKey,
                    cancellationToken);

            if (existingRecord == null)
                throw;

            return await GetReplayResultAsync(
                existingRecord,
                requestHash,
                cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }

    }

    private static void ValidateRequest(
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


    private async Task<CreateOrderResult> GetReplayResultAsync(
        IdempotencyRecord existing,
        string requestHash,
        CancellationToken cancellationToken)
    {
        if (existing.RequestHash != requestHash)
        {
            throw new ConflictException(
                "Idempotency-Key was already used with a different request.");
        }

        if (existing.OrderId is null)
            throw new InvalidOperationException("Idempotency record has no associated order.");

        var order = await _db.Orders
            .AsNoTracking()
            .Include(x => x.OrderItems)
            .FirstOrDefaultAsync(
                x => x.Id == existing.OrderId.Value,
                cancellationToken);

        if (order == null)
        {
            throw new InvalidOperationException(
                "Idempotency record has no corresponding order.");
        }

        return new CreateOrderResult(
            MapToResponse(order),
            true);
    }

    private async Task UpdatePaymentResultAsync(
    Guid attemptId,
    Guid orderId,
    PaymentStatus paymentStatus,
    OrderStatus orderStatus,
    CancellationToken cancellationToken)
    {
        await using var transaction =
            await _db.Database.BeginTransactionAsync(cancellationToken);

        var attemptRows = await _db.PaymentAttempts
            .Where(x =>
                x.Id == attemptId &&
                x.Status == PaymentStatus.Processing)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(x => x.Status, paymentStatus)
                    .SetProperty(x => x.CreatedAt, DateTime.UtcNow),
                cancellationToken);

        if (attemptRows == 0)
            throw new ConflictException(
                "Payment attempt status has changed.");

        var orderRows = await _db.Orders
            .Where(x =>
                x.Id == orderId &&
                x.Status == OrderStatus.Processing)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(
                    x => x.Status,
                    orderStatus),
                cancellationToken);

        if (orderRows == 0)
            throw new ConflictException(
                "Order status has changed.");

        await transaction.CommitAsync(cancellationToken);
    }
    private static string CalculateHash(object items)
    {
        var json = JsonSerializer.Serialize(items);

        var bytes = SHA256.HashData(
            Encoding.UTF8.GetBytes(json));

        return Convert.ToHexString(bytes);
    }

    private static OrderResponse MapToResponse(Order order)
    {
        return new OrderResponse
        {
            Id = order.Id,
            Status = order.Status,
            TotalAmount = order.TotalAmount,
            CreatedAt = order.CreatedAt,
            Items = order.OrderItems.Select(x => new OrderItemResponse
            {
                ProductId = x.ProductId,
                Quantity = x.Quantity,
                UnitPrice = x.UnitPrice
            }).ToList()
        };
    }

    private static bool IsIdempotencyUniqueViolation(DbUpdateException exception)
    {
        var sqlException = exception.InnerException
            as Microsoft.Data.SqlClient.SqlException;

        return sqlException != null
            && (sqlException.Number == 2601 ||
                sqlException.Number == 2627)
            && sqlException.Message.Contains(
                "UX_IdempotencyRecords_Key",
                StringComparison.OrdinalIgnoreCase);
    }
}



//??? ????? ?? Unknown ?? Processing ???:
//-????? ?? Payment Provider ????? ?????? ???? ?? ??????? ???????.
//- ??? ?????? ???? ????? ????? ?? Confirm ??????.
//- ??? ?????? ?????? ????? ????? ????? ?? ???? ???? ???? ????? ??????.
//- ??? ???? ?????? ???? ???? ????? PaymentUnknown ?? ??? ??????.
