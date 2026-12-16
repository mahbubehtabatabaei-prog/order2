using ProductOrder.Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;
using ProductOrder.Application.DTOs;
using ProductOrder.Application.Interfaces;

namespace ProductOrder.API.Controllers
{
    [ApiController]//قبل از ورود به اکشن اعتبار سن
    [Route("orders")]
    public class OrdersController : ControllerBase
    {
        private readonly IOrderService _orderService;

        public OrdersController(IOrderService orderService)
        {
            _orderService = orderService;
        }

        [HttpGet("{id:guid}")]
        public async Task<IActionResult> GetById(
        Guid id,
        CancellationToken cancellationToken)
        {
            var order = await _orderService.GetByIdAsync(
                id,
                cancellationToken);

            if (order is null)
                throw new NotFoundException("Order not found.");

            return Ok(order);
        }


        [HttpPost]
        public async Task<IActionResult> Create(
            [FromBody] CreateOrderRequest request,
            [FromHeader(Name = "Idempotency-Key")]
        string idempotencyKey,
            CancellationToken cancellationToken)
        {
            var result = await _orderService.CreateAsync(
                request,
                idempotencyKey,
                cancellationToken);

            if (result.IsReplay)
            {
                return Ok(result.Order);
            }

            return Created(
                $"/orders/{result.Order.Id}",
                result.Order);
        }

        [HttpPost("{id:guid}/cancel")]
        public async Task<IActionResult> Cancel(
            Guid id,
            CancellationToken cancellationToken)
        {
            var result = await _orderService.CancelAsync(id, cancellationToken);
            return Ok(result);
        }
        [HttpPost("{id:guid}/confirm")]
        public async Task<IActionResult> Confirm(
    Guid id,
    CancellationToken cancellationToken)
        {
            var result = await _orderService.ConfirmAsync(
                id,
                cancellationToken);

            return Ok(result);
        }

    }
}

