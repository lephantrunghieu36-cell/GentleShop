# 🛒 E-Commerce Platform for GentleShop

GentleShop is an AI-powered e-commerce platform designed to provide customers with a convenient and personalized online shopping experience. The system allows users to browse products, search for items, view product details, manage shopping carts, and place orders through multiple payment methods, including Cash on Delivery (COD) and VNPay.

---

## 🚀 Features

### GentleShop E-commerce Website
- Admin Management: Manage products, categories, orders, inventory, and customer information
- Product Search: Search and filter clothing products by name, category, size, and color
- Shopping Cart: Add, update, and remove products from the cart
- Checkout & Payment: Process orders with Cash on Delivery (COD) and bank transfer via SePay

### 🤖 Groq API Integration
- AI-powered product and inventory queries by size, color, and available quantity
- Context-aware product search based on descriptions and categories
- Natural language queries for product availability and stock information
- AI-assisted product information retrieval and customer support
### ☁ Media & Email Management
- Media files handling via Cloudinary
- Email notifications using Google Email Service:
  - Account registration
  - Reset passwords
  - Order information sending

### 💳 Payment Integration (SePay)
- Secure payment gateway
- Transaction verification handling

---

## 🏗 System Architecture

```
User
 ├── Browse Products
 │      ├── Search Products
 │      └── View Product Details
 │
 ├── Shopping Cart
 │      ├── Add Products to Cart
 │      ├── Update Product Quantity
 │      └── Remove Products from Cart
 │
 └── Checkout
 |      ├── Enter Shipping Information
 |      ├── Select Payment Method
 |      ├── COD Payment
 |      ├── Bank Transfer via VNPay
 |      └── Place Order
 |
 |       
 └── Chatbot
        ├── Ask Product Consultation
        ├── Check Real-time Stock Quantity
        ├── Recommend Products Based on Stock
        └── Generate Responses Using AI Prompt

Employee      
 ├── Product Management
 │      ├── Add Products
 │      ├── Update Products
 │      └── Delete Products
 │
 ├── Category Management
 ├── Brand Management
 │
 ├── Inventory Management
 │      └── Manage Product Variants
 │             ├── View List
 │             ├── Import
 │             └── Export
 │
 ├── Order Management
 │      ├── View Orders
 │      ├── Update Order Status
 │      └── Manage Payments
 │
 └── Customer Management
        └── View Customer Information

Admin
 ├── User Management
 │      ├── Add Users
 │      ├── View Users
 │      └── Delete Users
 │
 ├── View Statistics

```

---

## 🛠 Tech Stack

### Backend
- ASP.NET
- RESTful APIs

### AI Services
- Groq API

### Database
- SQL Server

### External Services
- Google Email Service
- VNPay Payment Gateway

---

## ⚙ Installation

```bash
# Clone repository
git clone https://github.com/lephantrunghieu36-cell/GentleShop

# Run project
Click Run in Visual Studio 2026
```

---

## 🔐 Environment Variables

Setup your keys in appsettings.json:

```
{
  "EmailSettings": {
    "Username": "<your-email>",
    "Password": "<your-password>"
  },
  "Groq": {
    "ApiKey": "<your-key>",
    "BaseUrl": "https://api.groq.com/openai/v1",
    "Model": "<your-model>"
  }
}

```

---

## Screenshots


---

## 📌 Future Improvements
- Multi-language support
- Mobile app integration
- Responsive UI Optimization

