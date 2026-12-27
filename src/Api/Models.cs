namespace FoodOrder.Api;

public enum OrderType { Restaurant, Catering }
public enum Fulfilment { Pickup, Delivery }
public enum OrderStatus { New, QuoteRequested, Confirmed, Preparing, Ready, Completed, Cancelled }

public class Category { public int Id { get; set; } public string Name { get; set; } = ""; public int SortOrder { get; set; } }

public class MenuItem
{
    public int Id { get; set; }
    public int CategoryId { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public decimal Price { get; set; }              // restaurant price, or per-person for catering packages
    public bool IsCateringPackage { get; set; }
    public int MinGuests { get; set; }              // catering only
    public int ServesPerUnit { get; set; } = 1;     // tray serves X
    public bool IsAvailable { get; set; } = true;
    public string DietaryTags { get; set; } = "";   // e.g. "vegetarian,gluten-free-option"
}

public class Order
{
    public int Id { get; set; }
    public string OrderNumber { get; set; } = "";
    public OrderType Type { get; set; }
    public Fulfilment Fulfilment { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.New;
    public string CustomerName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? Address { get; set; }
    public DateTimeOffset? ScheduledFor { get; set; }  // catering date/time
    public int? GuestCount { get; set; }               // catering only
    public string? Notes { get; set; }                 // dietary / setup instructions
    public decimal Subtotal { get; set; }
    public decimal Tax { get; set; }
    public decimal Total { get; set; }
    public decimal DepositDue { get; set; }            // catering: 25% default
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public List<OrderLine> Lines { get; set; } = new();
}

public class OrderLine
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int MenuItemId { get; set; }
    public string ItemName { get; set; } = "";   // snapshot
    public decimal UnitPrice { get; set; }       // snapshot
    public int Quantity { get; set; }            // items, or guests for per-person packages
    public decimal LineTotal { get; set; }
}

public record OrderLineRequest(int MenuItemId, int Quantity);
public record CreateOrderRequest(string CustomerName, string Phone, string Fulfilment, string? Address, string? Notes, List<OrderLineRequest> Lines);
public record CreateCateringRequest(string CustomerName, string Phone, string Fulfilment, string? Address, DateTimeOffset ScheduledFor, int GuestCount, string? Notes, List<OrderLineRequest> Lines);
public record StatusRequest(string Status);

public record LoginRequest(string Username, string Password);
