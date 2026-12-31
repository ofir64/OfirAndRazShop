
# OfirAndRaz Shop – AI-Powered Online Shop

An online electronics shop built with **ASP.NET Core MVC (.NET 9)**, **C#** and **Entity Framework Core**,
with an **AI shopping assistant** connected to the real shop catalog.

Introduction to Computer Communications – Project 2027  
Developed by: Ofir & Raz

---

## Table of contents
1. [Requirements](#requirements)
2. [How to run](#how-to-run)
3. [Test accounts](#test-accounts)
4. [Test credit cards (simulated payment)](#test-credit-cards-simulated-payment)
5. [AI assistant setup](#ai-assistant-setup)
6. [Features](#features)
7. [Project structure](#project-structure)
8. [How the main requirements are implemented](#how-the-main-requirements-are-implemented)
9. [Demonstrating the communication requirements](#demonstrating-the-communication-requirements)

---

## Requirements
- **Visual Studio 2022** with the **ASP.NET and web development** workload
- **.NET 9 SDK** (installed with the workload above)
- **SQL Server LocalDB** (installed with the workload above)
- Internet connection – only for the AI assistant, Google Fonts and Bootstrap Icons

## How to run
1. Open `OfirAndRazShop.sln` in Visual Studio.
2. Press the green **▶ https** button (or F5).
3. If Visual Studio asks to trust the development HTTPS certificate, click **Yes**.

**No manual database setup is needed.** On the first run the application automatically:
- creates the database and applies all EF Core migrations,
- creates the roles (`Admin`, `Customer`),
- creates the test users,
- adds 5 categories and 27 realistic products with images.

> The AI assistant needs an API key – see [AI assistant setup](#ai-assistant-setup).
> Without a key the whole shop works normally and the chat shows a clear "not configured" message.

## Test accounts

| Role | Email | Password |
|---|---|---|
| Administrator | `admin@ofirrazshop.com` | `Admin123!` |
| Customer | `noa.levi@gmail.com` | `Customer123!` |
| Customer | `daniel.cohen@gmail.com` | `Customer123!` |

New users can also register from the site. Every new registration automatically gets the **Customer** role.

## Test credit cards (simulated payment)
No real payment is made and card details are **never stored**.

| Card number | Result |
|---|---|
| `4242 4242 4242 4242` | Payment approved |
| `4000 0000 0000 0002` | Payment declined |
| `4000 0000 0000 9995` | Insufficient funds |

Use any future expiry date (for example `12/28`) and any 3-digit CVV.
The card number must pass a Luhn check and the expiry date must not be in the past.

## AI assistant setup
The assistant uses the **Google Gemini API** (free tier). The API key is kept **server-side only**
and is **not included in the source code** for security reasons.

1. Create a free API key at [Google AI Studio](https://aistudio.google.com) → **Get API key**.
2. In Visual Studio, right-click the project **OfirAndRazShop** → **Manage User Secrets**.
3. Paste the following and save:

```json
{
  "AiAssistant": {
    "ApiKey": "YOUR_API_KEY"
  }
}
```

Other settings are in `appsettings.json` (section `AiAssistant`):

| Setting | Meaning |
|---|---|
| `Model` | Main Gemini model |
| `FallbackModel` | Model used if the main model is overloaded |
| `Endpoint` | Gemini REST endpoint |
| `TimeoutSeconds` | Maximum waiting time for an AI answer |
| `SimulateFailure` | `true` = simulate an AI failure (for the defense). Works without restarting the app |

## Features

### Customers and guests
- Browse the catalog and product details (guests too)
- Search by full or partial name, category or keyword
- Filter by category, price range, availability and discount
- Sort by price (ascending/descending) and popularity (total units sold)
- Shopping cart: add, change quantity, remove, clear
  - Guests: cart kept in the **Session**
  - Logged-in customers: cart kept in the **database**; a guest cart is merged after login
- **Buy Now** for a single product (the cart is not changed)
- Checkout with a simulated payment (login required)
- Order history with the current status of each order
- **AI shopping assistant** available on every page

### Administrator
- Dashboard: products, orders, revenue, customers, low stock, recent orders
- Products: add, edit, hide/show, remove (soft delete), upload images
- Stock replenishment (atomic) and price management
- Discounts with start and end dates (maximum 7 days); the original price is shown crossed out while active
- Categories: add, edit, delete (at least 4 categories are always kept)
- Orders: view all orders, filter, update status (Pending, Processing, Shipped, Delivered)
- Customers: view registered customers and the order history of each one

## Project structure

```
OfirAndRazShop/
├── Controllers/        MVC controllers (shop, cart, checkout, orders, admin, AI assistant)
├── Data/               ApplicationDbContext, migrations, DbSeeder (initial data)
├── Models/             Entities (Product, Category, CartItem, Order, OrderItem) and view models
├── Services/           CartService, GeminiAiService, PaymentSimulator, ShopUserManager
├── Views/              Razor views
├── wwwroot/            CSS, JavaScript (chat.js), product images
├── Program.cs          Services, middleware, security settings
└── appsettings.json    Connection string and AI settings (no secrets)
```

## How the main requirements are implemented

### Stock and concurrency (last unit)
At checkout, stock is reduced with a **single conditional, atomic SQL update** inside a **database transaction**:

```sql
UPDATE Products SET StockQuantity = StockQuantity - @qty
WHERE Id = @id AND StockQuantity >= @qty AND IsHidden = 0 AND IsDeleted = 0
```

If two customers try to buy the last unit at the same time, only one update succeeds; the other customer
gets a clear "just sold out" message. A database **CHECK constraint** (`StockQuantity >= 0`) guarantees that
stock can never become negative.

### No duplicate orders
Every checkout page gets a unique `CheckoutId` (GUID) with a **unique index** in the database.
A double-click, refresh or second submit with the same id cannot create another order or reduce stock again –
the customer is redirected to the existing order.

### Failed payments
Stock is reserved, then the payment is simulated, inside the same transaction.
If the payment fails, the transaction is **rolled back**, so stock is not reduced.

### Prices are always calculated on the server
At checkout the server recalculates prices, active discounts and stock from the database.
If the total changed since the customer opened the checkout page, the payment is stopped and the new total is shown.

### Removed products and old orders
Products are **soft-deleted** (`IsDeleted`), and every order item stores a snapshot of the product name and price.
Old orders stay correct even after a product is removed or its price changes.

### AI assistant flow
1. The browser sends the question as **JSON** (`POST /Assistant/Ask`) to the MVC server.
2. The server retrieves the visible products from the database (hidden/removed products are never sent).
3. The server sends the question and product data to the **Gemini API** (the browser never calls the AI directly).
4. The AI returns an answer and recommended **product IDs** (structured JSON).
5. The server **verifies every ID** against the database and ignores invalid, hidden or out-of-stock products,
   shows at most 3 products, and builds the product cards **only from database values** (name, price, specifications, stock).
6. If no valid product remains, the chat shows "No suitable products were found".

Additional safety: server-side budget check, automatic retry and fallback model, timeout handling,
rate limiting (10 questions per minute → HTTP 429), and the AI can never change prices, stock, orders or payments.

### Security
- Role-based authorization on the server (`[Authorize(Roles = "Admin")]`, `[Authorize(Roles = "Customer")]`)
- Customers can see only their own orders (another customer's order returns 404)
- Anti-forgery tokens on all POST requests (including the AI chat)
- HTTPS everywhere; checkout uses `[RequireHttps]`
- Login and session cookies are `HttpOnly` and `Secure`
- Server-side validation of all prices, stock, discounts, quantities and uploaded images
- Friendly error pages for HTTP status codes (404, 403, ...)

## Demonstrating the communication requirements

| Requirement | Where to see it |
|---|---|
| GET / POST | Search and filters use GET; cart, checkout and admin forms use POST |
| HTTP status codes | 200, 302 redirects, 400, 404 (`/Products/Details/999`), 429 (AI rate limit), 503 (AI failure) |
| Cookies / Sessions | DevTools → Application → Cookies: `.AspNetCore.Identity.Application`, `.AspNetCore.Session`, `.AspNetCore.Antiforgery` |
| Authentication | Register / Login / Logout, Admin vs Customer pages |
| HTTPS | All pages, including payment, are served over `https://` |
| JSON requests/responses | DevTools → Network → `Ask` request: Payload and Response are JSON |
| External API | `Services/GeminiAiService.cs` – server-to-Gemini REST call |
| AI failure | Set `"SimulateFailure": true` in `appsettings.json` → the chat shows an error, the shop keeps working |
