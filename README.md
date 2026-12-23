# HER. — Beauty & Makeup E-Commerce Platform

**HER.** is a web-based beauty and makeup e-commerce platform developed to provide customers with a convenient online shopping experience. The platform allows customers to explore beauty products, manage shopping carts, place orders, maintain wishlists, and interact with the store.

It also provides an administrative dashboard for managing products, orders, coupons, and customer support.

---

## 1. Project Overview

The objective of HER. is to develop a centralized online beauty store that simplifies product discovery, shopping, ordering, and store management.

The platform includes separate customer and administrator functionalities, with secure authentication and database-driven operations.

### Main Objectives

- Provide an easy-to-use online beauty shopping experience.
- Allow customers to browse and purchase beauty products.
- Implement secure user registration and authentication.
- Manage shopping carts, wishlists, and customer orders.
- Provide administrators with product and order management tools.
- Support newsletter subscriptions and email notifications.
- Maintain customer and transaction information in SQL Server.

---

## 2. Technologies Used

| Technology | Purpose |
|---|---|
| C# | Application programming and backend logic |
| Blazor Web App | Interactive frontend |
| ASP.NET Core | Web application framework |
| ADO.NET | Database connectivity and SQL operations |
| Microsoft SQL Server | Relational database |
| ASP.NET Core Identity | Authentication and authorization |
| HTML5 | Web page structure |
| CSS3 | Styling and responsive design |
| MailKit | Email delivery through Gmail SMTP |
| JavaScript | Browser-side functionality and local storage integration |

*Technology versions should be confirmed from the project configuration files.*

---

## 3. Application Architecture

HER. follows a layered application structure that separates user interface components, application models, business logic, and database operations.

### Architecture Overview

```text
             CUSTOMER / ADMIN
                    |
                    v
          BLAZOR WEB APPLICATION
                    |
                    v
             APPLICATION SERVICES
                    |
          +---------+---------+
          |         |         |
          v         v         v
       Product    Cart      Order
       Service   Service   Service
          |         |         |
          +---------+---------+
                    |
                    v
             ADO.NET / SQL
                    |
                    v
             SQL SERVER DB

          Additional Services
          -------------------
          ASP.NET Core Identity
          Gmail Email Notifications
          Newsletter Service
          Wishlist Service
          Order Notifications
```

---

## 4. Main Functionalities

### Customer Features

- Customer registration and login.
- Email confirmation and password recovery.
- Browse available beauty and makeup products.
- View individual product details.
- Select available product shades where supported.
- Add products to the shopping cart.
- Update product quantities and remove cart items.
- Maintain cart data using browser local storage.
- Add products to a wishlist.
- Apply discount coupons during checkout.
- Place orders and store order information in SQL Server.
- View order information and status.
- Submit product ratings and reviews where eligible.
- Subscribe to newsletter updates.

### Administrator Features

The administrator dashboard provides access to store management operations.

- Add new products.
- Update existing products.
- Delete products.
- Manage product prices and stock quantities.
- View customer orders.
- Update order statuses.
- Create and manage discount coupons.
- View customer support requests.
- Reply to customer queries.
- Manage customer-facing store operations.

### Email Notifications

The platform includes email notification functionality through Gmail SMTP.

Supported notification workflows include:

- Account confirmation emails.
- Password recovery emails.
- Order confirmation emails.
- New product announcements to newsletter subscribers.
- Order delivery notifications.

---

## 5. Project Folder Structure

```text
HER/
│
├── Data/
│   └── Database context and Identity configuration
│
├── Models/
│   └── Application data models
│
├── Services/
│   ├── CartService.cs
│   ├── GmailEmailSender.cs
│   ├── NewsletterService.cs
│   ├── OrderNotificationService.cs
│   ├── OrderService.cs
│   ├── ProductService.cs
│   ├── StoreManagementService.cs
│   └── WishlistService.cs
│
├── Tests/
│   └── Project test files
│
├── Components/
│   └── Blazor pages and UI components
│
├── wwwroot/
│   └── Static assets, images and CSS
│
├── Program.cs
├── App.razor
├── Routes.razor
├── _Imports.razor
├── NewsletterSignup.razor
├── appsettings.json
└── README.md
```

---

## 6. Database

HER. uses Microsoft SQL Server as its relational database.

The database stores information related to customers, products, orders, reviews, coupons, and newsletter subscriptions.

### Main Database Tables

| Table | Purpose |
|---|---|
| AspNetUsers | Stores registered user accounts |
| AspNetRoles | Stores application roles |
| AspNetUserRoles | Maps users to roles |
| Products | Stores product information |
| ProductShades | Stores product shade variations |
| Orders | Stores customer orders |
| OrderItems | Stores individual items within orders |
| ProductReviews | Stores customer product reviews |
| Coupons | Stores discount coupon information |
| NewsletterSubscribers | Stores newsletter subscribers |
| SupportTickets | Stores customer support requests |

*The table list should be checked against the final SQL Server database before submission.*

### Database Configuration

1. Install Microsoft SQL Server.
2. Install SQL Server Management Studio (SSMS).
3. Create or restore the HER_DB database.
4. Configure the database connection string.
5. Run the application with the correct database configuration.

Example connection string:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=YOUR_SERVER;Database=HER_DB;Trusted_Connection=True;TrustServerCertificate=True;"
  }
}
```

Replace `YOUR_SERVER` with your SQL Server instance name.

**Important:** Never commit actual database passwords or private credentials to GitHub.

---

## 7. Installation and Setup

### Prerequisites

- Visual Studio 2022 or compatible .NET development environment.
- .NET SDK compatible with the project target framework.
- Microsoft SQL Server.
- SQL Server Management Studio.
- Git.

### Step 1: Clone the Repository

```bash
git clone YOUR_GITHUB_REPOSITORY_URL
```

### Step 2: Open the Solution

Open `HER.sln` in Visual Studio.

### Step 3: Configure the Database

Update the connection string in your local configuration or user secrets.

### Step 4: Configure Email Settings

Configure Gmail SMTP credentials using ASP.NET Core User Secrets:

```bash
dotnet user-secrets init
dotnet user-secrets set "EmailSettings:Email" "YOUR_GMAIL_ADDRESS"
dotnet user-secrets set "EmailSettings:AppPassword" "YOUR_GMAIL_APP_PASSWORD"
```

### Step 5: Restore Dependencies

```bash
dotnet restore
```

### Step 6: Build the Application

```bash
dotnet build
```

### Step 7: Run the Application

```bash
dotnet run
```

Open the localhost URL displayed in the terminal.

---

## 8. Security Implementation

The application incorporates the following security mechanisms:

- ASP.NET Core Identity for user authentication.
- Role-based authorization for administrative functionality.
- Password hashing through ASP.NET Core Identity.
- Server-side validation of application inputs.
- Parameterized SQL queries where implemented.
- Database constraints and relationships.
- Server-side product and stock validation during order processing.
- Protection of sensitive configuration credentials through local configuration and secrets.

---

## 9. Testing and Verification

The project includes testing and verification documentation for important shopping and order operations.

### Verified Functional Areas

- Product catalogue retrieval.
- Add to Cart operations.
- Cart quantity updates.
- Cart item removal.
- Cart persistence.
- Order creation.
- Product stock management.
- Database transaction handling.
- Input validation and error handling.

### Database Verification Queries

Check customer orders:

```sql
SELECT *
FROM dbo.Orders
ORDER BY OrderDate DESC;
```

Check order items:

```sql
SELECT *
FROM dbo.OrderItems;
```

Check product inventory:

```sql
SELECT
    ProductID,
    Name,
    StockQuantity
FROM dbo.Products;
```

Run the available project tests using:

```bash
dotnet test
```

---

## 10. Supporting Documentation

Additional technical documentation is included in the project repository.

| File | Description |
|---|---|
| DOCUMENTATION_INDEX.md | Index of supporting documentation |
| DEV_REFERENCE.md | Developer reference |
| VERIFICATION_REPORT.md | Technical verification report, if included |
| ADD_TO_CART_ORDER_VERIFICATION.md | Add to Cart and Order verification |
| FINAL_SUMMARY.txt | Project summary |

---

## 11. Future Enhancements

Potential improvements include:

- Online payment gateway integration.
- Advanced product filtering and search.
- Product recommendation functionality.
- Enhanced sales and inventory analytics.
- Customer order tracking improvements.
- Automated deployment and cloud hosting.

---

## 12. Conclusion

HER. demonstrates the development of a database-driven beauty and makeup e-commerce platform using modern Microsoft web technologies.

The project integrates customer shopping functionality, administrative store management, secure authentication, database operations, and email notifications into a single web application.

It provides practical implementation experience in frontend development, backend programming, database management, authentication, and software integration.

---

**Project:** HER. Beauty & Makeup E-Commerce Platform  
**Database:** Microsoft SQL Server  
**Framework:** ASP.NET Core Blazor Web App  
**Language:** C#  
**Repository:** YOUR_GITHUB_REPOSITORY_URL
