Online sales system.
________________________________________
I. Administration module (Admin Panel)
This is the area for store owners and business management staff.
1. Commodity management
• List of goods:
o Display information in table form: Representative image, Product name, SKU code, Product type, Selling price, Inventory quantity, Status (On sale / Stop selling / Out of stock).
• Add new goods:
o Data input form includes: Product name, SKU code (can be automatically created), Detailed description (using text editor), Input price (to calculate profit), Selling price, Inventory quantity, Unit of calculation (piece, kg, box...).
o Allows uploading multiple product images.
o Allows selecting Product Type (category) from the drop-down list.
• Repair goods:
o Edit all entered information when adding a new one.
• Delete goods:
o You should use "Soft delete" - that is, just hide it, not permanently delete it from the database to keep sales history data.
• Search and Filter:
o Search by Name, SKU Code.
o Filter by Goods Type, Status.
• Lock (Stop selling):
o Change the goods status to "Stop selling". This product will not be displayed on the website but will still be saved in the system.
• Manage Goods Type (Category):
o Function to Add / Edit / Delete types of goods (for example: Shirts, Jeans, Accessories). This is the parent section to group products.
2. Customer management
• List of customers:
o Display: Customer name, Phone number, Email, Address, Total spending, Current debt.
• Add new customers:
o Form to manually enter customer information (used when customers buy at the store or order by phone).
• View customer details:
o Display personal information.
o Display purchase history (list of purchased orders).
o Display debt history (list of debt purchases and payments).
•	Search:
o Search by Name, Phone Number, Email.
3. Manage purchase orders (Orders from customers)
• List of orders:
o Display: Order code, Customer name, Order date, Total amount, Status (New / Processing / Delivering / Completed / Canceled).
• View order details:
o Display customer information and delivery address.
o List of products in the order (name, quantity, unit price, amount).
o Total cost, shipping fee (if any), total payment.
o Payment method.
• Update order status:
o Allow Admin to change order status (for example, from "New" to "Processing").
o When switching to "Processing" or "Completed", the system must automatically deduct the inventory quantity of the corresponding products.
• Cancel order:
o Allow order cancellation. When canceling, the system must automatically refund the remaining inventory.
• Create order (Offline):
o The interface allows Admin to create new orders (for customers buying over the phone/in person), search for products and add them to cart, select customers (or create new ones).
• Print invoice:
o Generate a printed page (or PDF) summarizing order information.
4. Manage customer debt
• List of debts:
o List all customers with outstanding debt (debt amount > 0).
• Record payment (Create receipt):
o When the customer pays the debt, Admin goes to this section, selects the customer, and enters the payment amount.
o The system automatically updates the customer's remaining debt.
• Debt payment history:
o Review details of customer debt payments.
5. Commodity statistics
• Inventory report:
o List of all goods and current inventory quantity.
o Alerts for items that are low on stock (below a certain threshold, e.g. < 5).
• Report on best-selling products:
o Top 10 (or 20) best-selling products by quantity or revenue.
o Filter by time period (today, this week, this month).
• Long-term inventory report:
o Products that do not generate orders for X days (e.g. 30 days, 60 days).
6. Profit statistics (Profit/Loss)
• Revenue Report:
o Total value of sold orders (status "Completed").
o Filter by time.
• Cost of goods sold (COGS) report:
o Total warehouse value of sold products. (Calculated in: $\sum (\text{Input price} \times \text{Quantity sold})$ ).
• Gross Profit Report:
o Formula: Profit = Revenue - Cost of goods sold.
• Chart:
o Display column or line charts representing revenue and profits by day and month.
7. User management (Admin/Employee accounts)
• List of users:
o Displays accounts with access to the Administration Subsystem.
• Create employee accounts:
o Create a new account (Username, Password).
• Decentralization (for larger, but basic systems):
o Assign roles to the account (for example: Admin - full rights; Salesperson - only allowed to view and process orders).
• Account lock:
o Disable access for a departing employee.
________________________________________
II. Sales website (Frontend)
This is the interface that shoppers access and interact with.
1. Home page
• Slider/Banner: Displays prominent advertising and promotional images.
• List of products grouped by type:
o Display product blocks (sections), for example: "New arrivals", "Best sellers".
o Display blocks by Merchandise Type (e.g. "Shirts", "Jeans").
• Product card:
o Each product displays: Image, Name, Price.
o "Add to cart" or "View details" button.
2. Product catalog page
• When a user clicks on a type of merchandise (for example, "Shirts").
• Displays the category name.
• Display the product grid (grid) of all products in that category.
• Basic filter: Filter by price (Low to high, High to low), Latest.
• Pagination: Display (Page 1, 2, 3...) if there are too many products.
3. Product detail page
• Photo gallery: Displays large images and thumbnails of the product.
• Main information: Product name, Selling price, SKU code.
• Inventory status: Displays "In stock" or "Out of stock".
• Select quantity: The box allows users to enter or +/- the quantity they want to buy.
• "Add to cart" button.
• Detailed description: Displays the product's long description.
• Related products: Displays other products of the same type.
4. Cart (Cart)
• Displayed when the user clicks on the shopping cart icon.
• List of products in the cart:
o Display each item: Photo, Name, Unit price, Quantity (update allowed), Amount.
o "Delete" button to remove the product from the cart.
• Order summary:
o Display the Provisional Calculation (total cost of goods).
o "Continue shopping" button (return to home page/category).
o "Proceed to payment" button (go to page 5).
5. Checkout page
• If not logged in: Requires login or allows "Purchase without account".
• Recipient information:
o Input form: Full name, Phone number, Email.
o Input form: Address (Province/City, District/District, Ward/Commune, House number).
• Payment method:
o Allows selection, for example: "Cash on delivery (COD)" or "Bank transfer" (show STK information).
• Check your order again:
o Display the product list, total cost, shipping fee (if any).
o Displays the Final Total.
• "Order" button:
o After clicking, the system creates an order in Admin (with "New" status) and redirects the user to the "Order Successfully" page.
6. Account registration page
• Simple form: Full name, Phone number (or Email), Password, Re-enter password.
• "Register" button.
7. Login page
• Form: Phone number (or Email), Password.
• "Login" button.
• Link "Forgot your password?" (Advanced function: Send reset link via email/phone number).
8. Page to update shopper information (Personal page)
• Accessible only when logged in.
• Account Information tab:
o Allows viewing and editing: Full name, Email, Phone number.
o "Change password" function.
• Address Book tab:
o Allow Add/Edit/Delete shipping addresses for future purchases.
9. Purchased goods management page (Order history)
• Accessible only when logged in.
• Displays a list of all orders the user has placed.
• Each order displays: Order code, Order date, Total amount, Status (Processing, Delivered...).
• Allows clicking "View details" to review the products in that order.

 
Technology components:
🏗️ 1. Overview architecture
Your system will include:
• Backend (.NET Web API): A server that provides "doors" (called API - Application Programming Interface) so that the Frontend can get data (for example: GET /api/products) or send data (for example: POST /api/orders).
• Frontend (Angular): A Single Page Application (SPA) runs on the user's browser. It will call the Backend APIs to display the interface and perform functionality.
• Database (PostgreSQL): Where to store all data (users, products, orders...).
________________________________________
🖥️ 2. Frontend knowledge (Angular)
This is what you need to build the user interface.
• Basics of Angular:
o Components: "Bricks" that build the interface (e.g. LoginComponent, ProductListComponent, CartComponent).
o Modules (NgModule): How to organize and group components (eg AuthModule, ProductModule).
o Templates & Data Binding: How to display data (variable {{name_name }}) and handle events (button (click)="themVaoGio()").
• Form (Very important for Login, Registration, Payment):
o Reactive Forms: How to build dynamic, powerful forms. You will use FormGroup to manage login forms and FormBuilder to create complex payment forms.
o Validators: How to check data (for example, email is in the correct format, password is long enough).
• Communicate with Backend:
o HttpClientModule: Angular service for sending HTTP requests (GET, POST, PUT, DELETE) to the .NET API.
o Services: Where you should write the API calling logic (e.g. create an AuthService containing the login() function, a ProductService containing the getProducts() function).
• State Management:
o Shopping Cart: You need a place to store the shopping cart while users browse the web. The simplest way is to use a Service (for example, CartService) combined with BehaviorSubject (from RxJS) to notify other components (like the shopping cart icon on the header) when there are changes.
o localStorage: Used to save the shopping cart even when the user F5 returns to the page.
• Routing:
o RouterModule: Determines which components are displayed based on the URL (e.g. /login -> LoginComponent, /products/:id -> ProductDetailComponent).
• Security:
o AuthGuards: Used to protect pages (eg CanActivate). Users who are not logged in will not be able to access /checkout or /profile pages.
o HttpInterceptor: "Gatekeeper" for every HTTP request. You will use it to automatically attach an authentication token (JWT) to the header of each request sent to the .NET API after a user logs in.
________________________________________
🔧 3. Backend knowledge (.NET + PostgreSQL)
This is what you need to build the "brain" of the system.
• .NET platform:
o .NET Web API: Main framework for building RESTful APIs.
o Controllers: Classes that receive HTTP requests from Angular (e.g. ProductsController, OrdersController).
o Actions: Methods in the Controller correspond to actions (for example: [HttpGet("id")], [HttpPost]).
o Dependency Injection (DI): Core feature of .NET. You will "inject" Services into the Controller, "inject" DbContext into the Service.
• Communicate with Database (PostgreSQL):
o Entity Framework Core (EF Core): This is an ORM (Object-Relational Mapper). It allows you to write C# code to interact with PostgreSQL instead of writing raw SQL.
o Npgsql (Provider): Specific driver for EF Core to "talk" to PostgreSQL.
o DbContext: Class representing the session connecting to the database, managing data sets (for example: DbSet<Product> Products).
o LINQ: Query language (like SQL but written in C#) for you to get data (for example: context.Products.Where(p => p.Price > 100).ToList()).
o Migrations: EF Core tool to automatically create or update tables in PostgreSQL based on your Model (POCO) classes.
• Security & Authentication (Most Important for Login):
o ASP.NET Core Identity: (Recommended) A .NET out-of-the-box system for managing users, roles, password hashing, and login/registration processes.
o Password Hashing: Never save passwords in plaintext. ASP.NET Identity will automatically hash and check your passwords for you (using a secure algorithm like BCrypt).
o JWT (JSON Web Tokens): The most popular authentication mechanism for APIs.
1.	When the user logs in successfully, .NET will create a Token string (JWT) containing user information (such as UserID, Role) and send it to Angular.
2.	Angular saves this Token (in localStorage).
3.	With every subsequent request (like a purchase), Angular attaches this Token to the Header.
4.	.NET will authenticate this Token to know "who" is sending the request without asking for the password again.
o Attribute [Authorize]: You just need to add [Authorize] above an Action (for example: [HttpPost] public IActionResult CreateOrder(...)) so that .NET automatically checks if the request has a valid Token attached.
• Business processing (Business Logic):
o Service Layer: Where you place the main logic (for example, OrderService contains the CreateOrder function). Controller should only call this Service.
o Validation: Check input data (for example, use FluentValidation library to ensure purchase quantity > 0, address cannot be empty).
o DTO (Data Transfer Objects): Create separate classes to transfer data between Angular and .NET (eg LoginRequestDto, CreateOrderDto) instead of using the database Model directly.
•	CORS (Cross-Origin Resource Sharing):
o Because Angular (e.g. localhost:4200) and .NET (e.g. localhost:5000) run in two different "sources", you are required to configure CORS in .NET to allow the browser to call the API.
________________________________________
🚀 4. Detailed flow: From Login to Purchase
Here's how the above technologies work together.
A. Login Flow
1.	Frontend (Angular):
o User enters email/password into a ReactiveForm in LoginComponent.
o When "Login" is pressed, the Component calls the login() function in AuthService.
o AuthService uses HttpClient to send POST request to http://localhost:5000/api/auth/login along with LoginRequestDto (containing email/pass).
2.	Backend (.NET):
o AuthController receives the request at Action [HttpPost("login")].
o Action calls Identity.SignInManager.PasswordSignInAsync() (or logic that checks the hashed password manually).
o If successful, Backend uses the JWT library to create a JWT Token string.
o The backend returns a JSON containing that Token (e.g. { "token": "..." }).
3.	Frontend (Angular):
o AuthService receives Token.
o Save this Token to localStorage.
o Navigate users to the home page (/home).
o HttpInterceptor configured: From this moment on, every HttpClient request (like getProducts, postOrder) will automatically get the Token from localStorage and add it to Header: Authorization: Bearer <token_cua_ban>.
B. Add to Cart Flow (Client-side)
1.	Frontend (Angular):
o User on product detail page, click "Add to cart".
o The (click) event calls the addToCart(product) function in ProductDetailComponent.
o Component calls CartService.addItem(product).
o CartService (a client-side Service) adds products to an array or BehaviorSubject, then updates localStorage to save the cart.
o (No need to call Backend in this step).
C. Purchase Flow (Payment)
1.	Frontend (Angular):
o User goes to /checkout page. AuthGuard will check localStorage to see if there is a Token. If not, redirect to /login.
o User fills in shipping information in ReactiveForm in CheckoutComponent.
o Click "Order", Component calls OrderService.createOrder().
o OrderService (Angular) takes the cart from the CartService and the shipping information from the Form, packaging it into a CreateOrderDto.
o OrderService uses HttpClient to send POST to http://localhost:5000/api/orders (at this time, HttpInterceptor will automatically attach the Token).
2.	Backend (.NET):
o OrdersController receives the request at Action [HttpPost].
o This action has [Authorize]. .NET automatically reads the Token from the Header, validating it. If valid, it knows the UserID of the person placing the order.
o Controller calls IOrderService.CreateNewOrderAsync(orderDto, userId).
o This is the most important operation: a. Start a Database Transaction (EF Core). (Very important!) b. Check logic: Get information about products in the cart (from the database, do not believe the price sent by the client). c. Check inventory: SELECT and lock product lines to check quantity. d. If there are enough goods: INSERT a new row into the Orders table. e. Get the newly created OrderID, INSERT multiple rows into the OrderItems table (corresponding to the products in the cart). f. UPDATE the Products table to subtract inventory quantity. g. (Optional) INSERT into CustomerDebt table if COD payment. h. Commit Transaction. If there are any errors in the above steps, the entire thing will be Rollback (cancelled).
o Backend returns Ok() (HTTP 200) or BadRequest() (HTTP 400) if out of stock.
3.	Frontend (Angular):
o OrderService receives results.
o If successful: Delete cart (in CartService and localStorage), notify success and redirect user to "Thank you" page.
o If failed (e.g. "Out of stock"): Display an error to the user.
