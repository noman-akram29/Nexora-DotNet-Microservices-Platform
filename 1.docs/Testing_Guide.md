# Comprehensive Testing Guide (End-To-End) MicroserviceShop System

This document details the steps to start the system, test through API Gateway, Token allocation mechanism, and view the event stream transmitted through RabbitMQ.

---

## Part 1. Preparation & Warm-up

### Step 1: Start Infrastructure

The system requires **PostgreSQL** and **RabbitMQ** to run in the background. Start Docker containers:

```bash
# Fire up Docker Desktop and run the following command (or docker-compose configuration if available)
docker start <postgres_container_name>
docker start <rabbitmq_container_name>

# Make sure PostgreSQL runs on port 5433 (depending on your system configuration).
# Make sure RabbitMQ runs on port 5673 and Management UI on port 15673.
```

### Step 2: Update Database (Migrations)

If you don't have a DB yet, create it:

- **Create DB for AuthService:**
  ```bash
  cd t:\TryHard_IT_Project\Intern\MicroserviceShop\AuthService
  dotnet ef database update
  ```
- **Create DB for CustomerService:**
  ```bash
  cd t:\TryHard_IT_Project\Intern\MicroserviceShop\CustomerService
  dotnet ef database update
  ```

### Step 3: Run Services (Need to Open Different Terminal Windows)

Open **3 separate Terminals** to run the services one after another:

- **Terminal 1 — ApiGateway**

  ```bash
  cd t:\TryHard_IT_Project\Intern\MicroserviceShop\ApiGateway
  dotnet run
  ```

  _Identifying signs:_ `Now listening on: http://localhost:5000`

- **Terminal 2 — AuthService**

  ```bash
  cd t:\TryHard_IT_Project\Intern\MicroserviceShop\AuthService
  dotnet run
  ```

  _Identifying signs:_ `Now listening on: http://localhost:5017`

- **Terminal 3 — CustomerService**
  ```bash
  cd t:\TryHard_IT_Project\Intern\MicroserviceShop\CustomerService
  dotnet run
  ```
  _Identifying signs:_ `Now listening on: http://localhost:5123`

---

## Part 2. Instructions for Testing Using Postman

**Important note:** Communication with the entire system MUST go through a single port, **ApiGateway (Port 5000)**. Do not call directly into the small Service Port (eg 5017, 5123).

### Step 1: Import Existing Collection

We have already created the Collection file.

1. Start **Postman** software.
2. Click the **Import** button in the top left corner.
3. Drag and drop the file `MicroserviceShop.postman_collection.json` (located in the project's root directory) into Postman.

### Step 2: Test Registration Flow – Event Broadcast

1. Find the folder `Auth Service` > `1. Register`.
2. Open the request and look at the **Body** tab. For example:
   ```json
   {
     "username": "nguyenvan",
     "email": "nguyenvan@gmail.com",
     "password": "Pass@1234"
   }
   ```
3. Click **Send**.
   - **Expectation:** Postman returns Http Status `201 Created`.
   - **Note:** Right at this moment, AuthService fired an event `UserRegisteredEvent` to the RabbitMQ system.

### Step 3: Login & Automatically Issue Tokens

1. Open request `Auth Service > 2. Login`.
2. Use the account you just registered:
   ```json
   {
     "username": "nguyenvan@gmail.com",
     "password": "Pass@1234"
   }
   ```
3. Click **Send**.
   - **Expectation:** Http Status `200 OK`.
   - **Special:** In this Postman request, a "Test script" code has been set up. When receiving the Token, it will AUTOMATICALLY save `accessToken` into the Global variable/Environment variable (named `{{jwt_token}}`).

### Step 4: Test to Get Confidential Data

Now that Postman has the Token stored in the variable, you can call any other API!

1. Open request `Customer Service > Get Customer List`.
2. Switch to the **Headers** tab, you will see the configuration: `Authorization : Bearer {{jwt_token}}`
3. Click **Send**.
   - **Expectation:** Successfully get the list. AT THE SAME TIME, you will see the record list of `"nguyenvan"` that you just registered appear in the record list. Do Event listening was successful!

---

## Part 3. How to View Events Sent Through Broker (RabbitMQ)

This helps you observe the actual "Messages" circulating between microservices.

### Open RabbitMQ's Management UI

1. Open browser (Chrome, Edge...)
2. Visit the page: **http://localhost:15673** (this is the Dashboard interface of RabbitMQ).
3. Log in:
   - **Username:** `guest`
   - **Password:** `guest`

### Observing the Queue System

1. In the horizontal menu bar of the web, click the **Queues** tab.
2. Find lines with names similar to `user-registered-event` or `customer-service-user-registered-consumer` (By default MassTransit automatically creates queue names based on the Class names of Message and Consumer).
3. **Important parameters to look at:**
   - Column **Ready**: Number of messages that are stuck and have not been read. (If it's 0, it means everything has been handled smoothly).
   - Column **Message rates** => Subcolumn **In / Out**: The In column flashes to show that the Publisher (AuthService) has sent it, the Out column flashes to show that the Consumer (CustomerService) has been captured for processing.

### Test RabbitMQ Manually

To clearly see Queue's operations, you should:

1. Go to Terminal of **CustomerService**, press `Ctrl + C` to turn it off (simulator CustomerService crashes).
2. Return to Postman, call the **Register** API again (Create another random user, eg `userb@gmail.com`).
3. Review the RabbitMQ page. Now the **Ready** Column will display the number `1`. Because the message is fired but there is no CustomerService to catch it. It will reside safely in the Queue.
4. Finally, re-enable **CustomerService**. You will see Terminal CustomerService immediately log: `"Profile created successfully"`, and the **Ready** number in RabbitMQ drops to 0. This demonstrates the power of asynchronous microservices!

---

### The Easiest Way to Read Message Content (Event Payload).

By default, when notifications fly through the Queue too quickly, you won't have time to see the Payload. To see the Event content, we do this:

1. Prerequisite state: **Turn off one Consumer Service** (in this example, turn off CustomerService). Leave the stuck message as the number `1` in the **Ready** column.
2. Click directly on the word `user-registered` (blue link) in the Name column on RabbitMQ.
3. In the new interface that appears, scroll down to the **"Get messages"** section.
4. Select **Ack Mode** as **`Nack message requeue true`** (Skip-message-and-put-back-in-queue). This option helps us take a copy to view, then return the original message to its original location for the Consumer to process later, without losing data!
5. Click the **"Get Message(s)"** button.
6. At this time, the screen will display some information, scroll down to the **Payload (bytes)** section. In here is the JSON string that AuthService just inserted, something like:
   ```json
   {
     "messageId": "1b5...b9e",
     "conversationId": "1b5...b9f",
     "sourceAddress": "rabbitmq://localhost:5673/.../...",
     ...
     "message": {
       "userId": "1234abcd-...",
       "username": "nguyenvan",
       "email": "nguyenvan@gmail.com",
       "registeredAt": "2026-02-25T14:40:00.00Z"
     }
   }
   ```
   _=> This is 100% real data transferred between servers!_
