# MassTransit Outbox Tables — Detailed explanation

> **Example throughout:** User registers account → AuthService publish `UserRegisteredEvent` → CustomerService & OrderService receives and saves data.

---

## Why need Outbox?

### Scenario WITHOUT Outbox (dangerous)

```
1. AuthService: INSERT User into DB          ✅ OK
2. AuthService: SaveChangesAsync()          ✅ OK  ← User is already in the DB
3. AuthService: Publish(UserRegisteredEvent) ← RabbitMQ suddenly DOWN
   → ❌ Event lost permanently!
   → Customer/CustomerProfile is never created
   → DB becomes inconsistent with other services
```

### Scenario WITH Outbox (safe)

```
1. AuthService: INSERT User into DB
2. AuthService: Publish(event)              ← Write to OutboxMessages (not sent to RabbitMQ yet)
3. AuthService: SaveChangesAsync()          ← 1 transaction: User + OutboxMessage saved together
    ↓ (Background Worker every 10s or immediately)
4. Worker reads OutboxMessages → sends to RabbitMQ
5. Sent successfully → Delete record from OutboxMessages
```

If RabbitMQ DOWN in step 4 → OutboxMessages still exist → Worker tries again → **Never lose an event!**

---

## Table 1: `OutboxMessages`

**Task:** Temporary store of events waiting to be sent to RabbitMQ.

### Important columns

| Column | Type | Meaning |
| ---------------- | ------------------- | -------------------------------------------------------------------------------------- |
| `SequenceNumber` | `bigint` (PK, auto) | Ascending order number — Worker processes in this order (FIFO) |
| `MessageId` | `uuid` | Unique message ID — avoid duplicate sending |
| `MessageType` | `text` | Full name of event class. For example: `urn:message:CommonService.Events:UserRegisteredEvent` |
| `Body` | `text` (JSON) | The entire event content is serialized into JSON |
| `Destination` | `text` (URI) | Exchange/queue on RabbitMQ will receive this message |
| `SentTime` | `timestamp` | Time to create message |
| `EnqueueTime` | `timestamp?` | If yes → delay delivery (send after X minutes) |
| `Headers` | `text?` (JSON) | Additional metadata (correlation ID, trace ID...) |
| `ContentType` | `text` | Serialize format. Usually `application/vnd.masstransit+json` |
| `OutboxId` | `uuid?` | FK links to `OutboxStates` |
| `ConversationId` | `uuid?` | Used to trace the entire flow of a request |
| `CorrelationId` | `uuid?` | Link events in a business workflow |

### Actual record example

```json
SequenceNumber : 1
MessageId      : "a1b2c3d4-..."
MessageType    : "urn:message:CommonService.Events:UserRegisteredEvent"
Body           : {
    "userId": "abc123",
    "username": "nguyenvana",
    "email": "a@gmail.com",
    "registeredAt": "2025-02-27T08:00:00Z"
  }
Destination    : "rabbitmq://localhost/CommonService.Events:UserRegisteredEvent"
SentTime       : "2025-02-27T08:00:00Z"
```

> **Note:** This table is usually **BLANK** under normal conditions because the Worker processes very quickly (< 1 second). Only see data when RabbitMQ is down.

---

## Table 2: `OutboxStates`

**Task:** Monitor processing status to avoid duplicate submissions when running multiple instances.

### The problem it solves

If running 2 `AuthService` instances in parallel, both Workers read OutboxMessages → send event twice → Consumer processes twice → duplicate data!

`OutboxStates` uses **Pessimistic Lock** (DB row lock) mechanism so that only 1 Worker can be processed at a time.

### Important columns

| Column | Type | Meaning |
| -------------------- | ------------ | --------------------------------------------------------------------------- |
| `OutboxId` | `uuid` (PK) | ID of the processing batch |
| `LockId` | `uuid` | ID the instance holding the lock — other instances that see this lock will ignore |
| `Created` | `timestamp` | When to create OutboxState |
| `Delivered` | `timestamp?` | Delivery completion time. `null` = processing or not processing |
| `LastSequenceNumber` | `bigint?` | Last SequenceNumber processed — Worker continues from here, does not read from the beginning |
| `RowVersion` | `bytea?` | Optimistic concurrency control — avoid race conditions when updating |

---

## Table 3: `InboxStates`

**Task:** Remember processed events to prevent Consumers from receiving duplicate messages (Idempotency).

### The problem it solves

RabbitMQ uses **"At-least-once delivery"** — ensuring the event arrives at least once, but **can arrive twice** (due to network instability, consumer ack failure...).

Without `InboxStates`:

```
Event UserRegisteredEvent arrives 1st time → Create Customer ✅
Event UserRegisteredEvent arrives 2nd time → Duplicate Customer ❌
```

The `InboxStates` table contains:

```
Event arrives 1st time → Create Customer → Record MessageId in InboxStates ✅
Event arrives 2nd time → Check InboxStates → MessageId already exists → Ignore ✅
```

### Important columns

| Column | Type | Meaning |
| -------------------- | ------------ | ------------------------------------------------------------- |
| `MessageId` | `uuid` | ID of the received event (PK combined with ConsumerId) |
| `ConsumerId` | `uuid` | ID of the Consumer class that receives the event — each Consumer has a unique ID |
| `LockId` | `uuid` | Lock to avoid 2 instances processing the same message |
| `Received` | `timestamp` | Time to receive message |
| `ReceiveCount` | `int` | Count the number of reception attempts (increased if there is a retry) |
| `Consumed` | `timestamp?` | Time of successful processing. `null` = processing |
| `Delivered` | `timestamp?` | When to ack about RabbitMQ |
| `ExpirationTime` | `timestamp?` | After this time, the record is automatically cleaned up |
| `LastSequenceNumber` | `bigint?` | Sync with OutboxMessages if using request/response pattern |

---

## Full flow overview

```
[AuthService]
    Publish(UserRegisteredEvent)
         ↓ SaveChangesAsync() — 1 transaction
    [OutboxMessages]: { Body: {...}, Destination: "rabbitmq://.../user-registered" }
    [OutboxStates]:   { LockId: "instance-1", LastSequenceNumber: null }
         ↓ Background Worker (a few seconds)
    [RabbitMQ Exchange: CommonService.Events:UserRegisteredEvent]
         ↓ Fan-out
    ┌────────────────────────────┬────────────────────────────────┐
    ▼                            ▼
[CustomerService queue]    [OrderService queue]
[InboxStates]: MessageId   [InboxStates]: MessageId
→ Create Customer             → Create CustomerProfile
         ↓ Delete from OutboxMessages after successful delivery
    [OutboxMessages]: EMPTY ← Normal!
```

---

## How to test Outbox

```cmd
# Pause RabbitMQ (PostgreSQL still runs normally)
docker pause rabbitmq

# Register a new account
# → Go to DB to see OutboxMessages and there will be a record waiting ✅

# Resume RabbitMQ
docker unpause rabbitmq
# → Worker sends itself, OutboxMessages automatically deletes
# → CustomerService & OrderService receives events and stores data ✅
```

---

## Default timing

| Parameters | Default | Customize |
| ------------------ | -------- | ------------------------------------------- |
| Query interval | 10 seconds | `o.QueryDelay = TimeSpan.FromSeconds(5)` |
| Message batch size | 100      | `o.MessageDeliveryLimit = 50`               |
| Query timeout | 30 seconds | `o.QueryTimeout = TimeSpan.FromSeconds(15)` |
