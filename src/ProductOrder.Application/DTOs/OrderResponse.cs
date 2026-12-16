using ProductOrder.Domain.Enums;
using System;
using System.Collections.Generic;
using System.Text;

namespace ProductOrder.Application.DTOs
{
    public class OrderResponse
    {
        public Guid Id { get; set; }

        public OrderStatus Status { get; set; }

        public decimal TotalAmount { get; set; }

        public DateTime CreatedAt { get; set; }

        public List<OrderItemResponse> Items { get; set; }
            = new();
    }

    public class OrderItemResponse
    {
        public int ProductId { get; set; }

        public int Quantity { get; set; }

        public decimal UnitPrice { get; set; }
    }
}
