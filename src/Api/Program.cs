using FoodOrder.Api;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;

var builder = WebApplication.CreateBuilder(args);
// Local: SQLite file. Production (Render+Neon): set DATABASE_URL to the Neon Postgres connection string.
var databaseUrl = Environment.GetEnvironmentVariable("DATABASE_URL");
// Neon gives a postgresql:// URI; Npgsql needs Host=...;Username=... format. Convert automatically.
if (!string.IsNullOrWhiteSpace(databaseUrl) && databaseUrl.StartsWith("postgres"))
{
    var uri = new Uri(databaseUrl);
    var userInfo = uri.UserInfo.Split(':', 2);
    databaseUrl = $"Host={uri.Host};Port={(uri.Port > 0 ? uri.Port : 5432)};Database={uri.AbsolutePath.TrimStart('/')};Username={Uri.UnescapeDataString(userInfo[0])};Password={Uri.UnescapeDataString(userInfo[1])};SSL Mode=Require;Trust Server Certificate=true";
}
builder.Services.AddDbContext<AppDbContext>(o =>
{
    if (!string.IsNullOrWhiteSpace(databaseUrl)) o.UseNpgsql(databaseUrl);
    else o.UseSqlite(builder.Configuration.GetConnectionString("Default") ?? "Data Source=foodorder.db");
});
// Render provides PORT; bind to it in production.
var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(port)) builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddSignalR();
// CORS: localhost for dev + your Cloudflare Pages domain via CORS_ORIGINS (comma-separated).
var corsOrigins = (Environment.GetEnvironmentVariable("CORS_ORIGINS") ?? "http://localhost:4200")
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
builder.Services.AddCors(o => o.AddPolicy("Dev", p =>
    p.WithOrigins(corsOrigins).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));

var app = builder.Build();
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
    SeedData.Initialize(db);
}
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(o => { o.SwaggerEndpoint("/swagger/v1/swagger.json", "FoodOrder v1"); o.RoutePrefix = string.Empty; });
}
app.UseCors("Dev");


// --- Admin auth (step 3): simple signed token, credentials from config/env ---
// Set Admin__Username, Admin__Password, Admin__SigningKey in environment for production.
string AdminUser() => builder.Configuration["Admin:Username"] ?? "admin";
string AdminPass() => builder.Configuration["Admin:Password"] ?? "admin123"; // DEV ONLY default
string SigningKey() => builder.Configuration["Admin:SigningKey"] ?? "dev-only-signing-key-change-me-32chars!";
string MakeToken()
{
    var payload = Convert.ToBase64String(Encoding.UTF8.GetBytes($"admin|{DateTimeOffset.UtcNow.AddHours(8).ToUnixTimeSeconds()}"));
    using var h = new HMACSHA256(Encoding.UTF8.GetBytes(SigningKey()));
    var sig = Convert.ToBase64String(h.ComputeHash(Encoding.UTF8.GetBytes(payload)));
    return $"{payload}.{sig}";
}
bool ValidToken(string? token)
{
    if (string.IsNullOrWhiteSpace(token) || !token.Contains('.')) return false;
    var parts = token.Split('.', 2);
    using var h = new HMACSHA256(Encoding.UTF8.GetBytes(SigningKey()));
    var sig = Convert.ToBase64String(h.ComputeHash(Encoding.UTF8.GetBytes(parts[0])));
    if (sig != parts[1]) return false;
    var raw = Encoding.UTF8.GetString(Convert.FromBase64String(parts[0]));
    var exp = long.Parse(raw.Split('|')[1]);
    return DateTimeOffset.UtcNow.ToUnixTimeSeconds() < exp;
}
app.Use(async (ctx, next) =>
{
    if (ctx.Request.Path.StartsWithSegments("/api/admin"))
    {
        var header = ctx.Request.Headers.Authorization.ToString();
        var token = header.StartsWith("Bearer ") ? header[7..] : null;
        if (!ValidToken(token)) { ctx.Response.StatusCode = 401; await ctx.Response.WriteAsync("Admin login required."); return; }
    }
    await next();
});
app.MapPost("/api/auth/login", (LoginRequest req) =>
    req.Username == AdminUser() && req.Password == AdminPass()
        ? Results.Ok(new { token = MakeToken() })
        : Results.Unauthorized());

app.MapGet("/api/menu", async (AppDbContext db) => Results.Ok(new
{
    categories = await db.Categories.OrderBy(c => c.SortOrder).ToListAsync(),
    items = await db.MenuItems.Where(i => i.IsAvailable).ToListAsync()
}));

async Task<IResult> CreateOrder(AppDbContext db, IHubContext<OrderHub> hub, Order order, List<OrderLineRequest> lines)
{
    if (lines.Count == 0) return Results.BadRequest("At least one item is required.");
    foreach (var line in lines)
    {
        var item = await db.MenuItems.FindAsync(line.MenuItemId);
        if (item is null || !item.IsAvailable) return Results.BadRequest($"Item {line.MenuItemId} unavailable.");
        if (order.Type == OrderType.Catering && item.IsCateringPackage && (order.GuestCount ?? 0) < item.MinGuests)
            return Results.BadRequest($"{item.Name} needs minimum {item.MinGuests} guests.");
        order.Lines.Add(new OrderLine { MenuItemId = item.Id, ItemName = item.Name, UnitPrice = item.Price, Quantity = line.Quantity, LineTotal = item.Price * line.Quantity });
    }
    order.Subtotal = order.Lines.Sum(l => l.LineTotal);
    order.Tax = Math.Round(order.Subtotal * 0.13m, 2); // Ontario HST; make configurable per deployment
    order.Total = order.Subtotal + order.Tax;
    order.DepositDue = order.Type == OrderType.Catering ? Math.Round(order.Total * 0.25m, 2) : 0;
    order.OrderNumber = $"FO-{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..6]}";
    db.Orders.Add(order);
    await db.SaveChangesAsync();
    await hub.Clients.All.SendAsync("NewOrder", order.OrderNumber, order.Type.ToString(), order.Total);
    return Results.Created($"/api/orders/{order.Id}", order);
}

app.MapPost("/api/orders", async (CreateOrderRequest req, AppDbContext db, IHubContext<OrderHub> hub) =>
    await CreateOrder(db, hub, new Order
    {
        Type = OrderType.Restaurant, CustomerName = req.CustomerName, Phone = req.Phone,
        Fulfilment = Enum.Parse<Fulfilment>(req.Fulfilment, true), Address = req.Address, Notes = req.Notes
    }, req.Lines));

app.MapPost("/api/catering/orders", async (CreateCateringRequest req, AppDbContext db, IHubContext<OrderHub> hub) =>
{
    if (req.ScheduledFor < DateTimeOffset.UtcNow.AddHours(24))
        return Results.BadRequest("Catering needs at least 24 hours lead time.");
    return await CreateOrder(db, hub, new Order
    {
        Type = OrderType.Catering, Status = OrderStatus.QuoteRequested,
        CustomerName = req.CustomerName, Phone = req.Phone,
        Fulfilment = Enum.Parse<Fulfilment>(req.Fulfilment, true), Address = req.Address,
        ScheduledFor = req.ScheduledFor, GuestCount = req.GuestCount, Notes = req.Notes
    }, req.Lines);
});

app.MapGet("/api/orders/{id:int}", async (int id, AppDbContext db) =>
    await db.Orders.Include(o => o.Lines).FirstOrDefaultAsync(o => o.Id == id) is { } o ? Results.Ok(o) : Results.NotFound());

app.MapGet("/api/admin/orders", async (string? status, AppDbContext db) =>
{
    var q = db.Orders.Include(o => o.Lines).AsQueryable();
    if (!string.IsNullOrWhiteSpace(status)) q = q.Where(o => o.Status == Enum.Parse<OrderStatus>(status, true));
    return Results.Ok(await q.OrderByDescending(o => o.CreatedAt).ToListAsync());
});

app.MapPatch("/api/admin/orders/{id:int}/status", async (int id, StatusRequest req, AppDbContext db, IHubContext<OrderHub> hub) =>
{
    var order = await db.Orders.FindAsync(id);
    if (order is null) return Results.NotFound();
    order.Status = Enum.Parse<OrderStatus>(req.Status, true);
    await db.SaveChangesAsync();
    await hub.Clients.All.SendAsync("OrderStatusChanged", order.OrderNumber, order.Status.ToString());
    return Results.Ok(order);
});


app.MapPost("/api/admin/items", async (MenuItem item, AppDbContext db) =>
{ item.Id = 0; db.MenuItems.Add(item); await db.SaveChangesAsync(); return Results.Created($"/api/menu/{item.Id}", item); });
app.MapPut("/api/admin/items/{id:int}", async (int id, MenuItem input, AppDbContext db) =>
{
    var item = await db.MenuItems.FindAsync(id); if (item is null) return Results.NotFound();
    item.Name = input.Name; item.Description = input.Description; item.Price = input.Price;
    item.CategoryId = input.CategoryId; item.IsCateringPackage = input.IsCateringPackage;
    item.MinGuests = input.MinGuests; item.IsAvailable = input.IsAvailable; item.DietaryTags = input.DietaryTags;
    await db.SaveChangesAsync(); return Results.Ok(item);
});
app.MapDelete("/api/admin/items/{id:int}", async (int id, AppDbContext db) =>
{
    var item = await db.MenuItems.FindAsync(id); if (item is null) return Results.NotFound();
    item.IsAvailable = false; await db.SaveChangesAsync(); return Results.Ok(item); // soft delete
});
app.MapGet("/api/admin/catering/calendar", async (AppDbContext db) =>
    Results.Ok(await db.Orders.Include(o => o.Lines)
        .Where(o => o.Type == OrderType.Catering && o.Status != OrderStatus.Cancelled)
        .OrderBy(o => o.ScheduledFor).ToListAsync()));

app.MapHub<OrderHub>("/hubs/orders");
app.Run();

public class OrderHub : Hub { }
