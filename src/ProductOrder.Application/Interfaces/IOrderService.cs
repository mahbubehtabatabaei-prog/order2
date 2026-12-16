using ProductOrder.Application.DTOs;
using System;
using System.Collections.Generic;
using System.Text;

namespace ProductOrder.Application.Interfaces
{
    public interface IOrderService
    {
        Task<CreateOrderResult> CreateAsync(
            CreateOrderRequest request,
            string idempotencyKey,
            CancellationToken cancellationToken);

        Task<OrderResponse> GetByIdAsync(
            Guid id,
            CancellationToken cancellationToken);

        Task<OrderResponse> CancelAsync(
            Guid id,
            CancellationToken cancellationToken);

        Task<OrderResponse> ConfirmAsync(
                Guid id,
                CancellationToken cancellationToken);

    }

    public record CreateOrderResult(
        OrderResponse Order,
        bool IsReplay);


}

