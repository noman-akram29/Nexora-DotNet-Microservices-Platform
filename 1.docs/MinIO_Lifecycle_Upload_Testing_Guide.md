# Test Guide: Image Upload Strategy with MinIO Lifecycle Policy

## Activity flow overview

```
[FE Upload Image]
      │
      ▼
POST /api/v1/media/upload
      │  (Upload to temp/)
      ▼
MinIO: shop-media/temp/{guid}.jpg   ← automatically deleted after 24h if not committed
      │
      ▼ (When the user submits the Create/Edit Product form)
POST /api/v1/products
      │  (BeforeSave: CommitFileAsync)
      ▼
MinIO: shop-media/products/{guid}.jpg  ← permanent file
      │
      ▼ (Save this URL to the DB)
PostgreSQL: products.thumbnail_url = "http://localhost:9000/shop-media/products/..."
```

> **Main benefit:** Photos uploaded and abandoned (user exits form, not submitted) will be automatically cleaned up by **MinIO after 24 hours** — no need for cron job or manual processing.

---

## Prerequisites

Before testing, ensure the following services are running:

```bash
# Start MinIO + Database + RabbitMQ via Docker
docker-compose up -d minio postgres rabbitmq

# Run ProductService (port 5002 according to launchSettings)
cd ProductService && dotnet run

# Run CustomerService (port 5003)
cd CustomerService && dotnet run
```

Access **MinIO Console**: http://localhost:9001
Login: `minioadmin` / `minioadmin`

---

## Step 1: Check that Lifecycle Policy is installed

Lifecycle Policy is automatically set when the file is first uploaded. After the first upload, go to MinIO Console:

1. Select bucket `shop-media`
2. Click tab **Lifecycle**
3. Check with rule: **delete-temp-after-24h** with Prefix `temp/`, Expiration `1 day`

Or use MinIO CLI (`mc`):

```bash
# Connect mc to MinIO local
mc alias set local http://localhost:9000 minioadmin minioadmin

# See the bucket's lifecycle policy
mc ilm ls local/shop-media
```

**Expected results:**
```
ID                    PREFIX  EXPIRY
delete-temp-after-24h temp/   1 day
```

---

## Step 2: Test Upload to temp/ folder

### 2.1. Use Swagger
Access: http://localhost:5002/swagger
Endpoint: **POST /api/v1/media/upload**  

Form data:
- Key: `file` (type: File)
- Value: select JPG/PNG image file

**Expected results (HTTP 200):**
```json
{
  "data": {
    "url": "http://localhost:9000/shop-media/temp/a1b2c3d4e5f6...jpg"
  }
}
```

> Note: The returned URL looks like `.../temp/...` — this is a temporary URL.

### 2.2. Confirm the file is in the temp/ directory

Go to MinIO Console → Bucket `shop-media` → folder `temp/`
Or via CLI:
```bash
mc ls local/shop-media/temp/
```

---

## Step 3: Test Commit — Create Product with just uploaded image

### 3.1. Use Swagger / Postman
Endpoint: **POST /api/v1/products**

Body (JSON):
```json
{
  "name": "Blue men's polo shirt",
  "description": "100% cotton",
  "categoryId": "<category-uuid>",
  "sku": "APO-001",
  "price": 250000,
  "costPrice": 150000,
  "stockQuantity": 100,
  "unit": "Piece",
  "lowStockThreshold": 10,
  "thumbnailUrl": "http://localhost:9000/shop-media/temp/a1b2c3d4e5f6...jpg",
  "imageUrls": [
    "http://localhost:9000/shop-media/temp/b2c3d4e5f6a1...jpg"
  ]
}
```

**Expected results (HTTP 201):**
```json
{
  "data": {
    "id": "...",
    "thumbnailUrl": "http://localhost:9000/shop-media/products/a1b2c3d4e5f6...jpg",
    "imageUrls": [
      "http://localhost:9000/shop-media/products/b2c3d4e5f6a1...jpg"
    ]
  }
}
```

> ⚠️ The URL in the response must change from `.../temp/...` → `.../products/...`

### 3.2. Confirm the file has been moved

```bash
# No more files in temp/ (deleted after commit)
mc ls local/shop-media/temp/

# The file is already in products/
mc ls local/shop-media/products/
```

---

## Step 4: Test the "Junk Photo" situation (Uploaded but not Submitted)

Purpose: Check that junk images are automatically cleaned by MinIO Lifecycle after 24 hours.

**Quick test method (no waiting 24 hours):**
Use `mc` to set expiry check manually:
```bash
# View the creation date of the temp object
mc stat local/shop-media/temp/<filename>

# List all objects in temp/ with time
mc ls --recursive local/shop-media/temp/
```

Files in `temp/` will be automatically deleted by MinIO after **24 hours from creation**. No further action required.

---

## Step 5: Test Update Product — Old images are not re-committed

When updating a product without changing the image (resend the old URL in `products/`):

**Body (JSON):**
```json
{
  "thumbnailUrl": "http://localhost:9000/shop-media/products/a1b2c3d4e5f6...jpg"
}
```

**Expected result:** The URL remains the same, unchanged.
*(CommitFileAsync automatically detects that the URL is not `temp/` and returns raw.)*

---

## Step 6: Test uploading Customer Avatar image

Similar to Product, use the endpoint of **CustomerService**:

- Upload avatar → POST `/api/v1/media/upload` (via CustomerService or ProductService gateway)
- Create/Edit customer with newly received temp URL → avatar is committed to `customers/`

```json
{
  "fullName": "Nguyễn Văn A",
  "phone": "0901234567",
  "avatarUrl": "http://localhost:9000/shop-media/temp/xxxx.jpg"
}
```

**Result:** `avatarUrl` in response must be `.../customers/xxxx.jpg`

---

## Checklist for quick checking

| # | Check step | Expected | Status |
|---|---|---|---|
| 1 | POST `/api/v1/media/upload` | The returned URL has `temp/` | ☐ |
| 2 | View MinIO folder `temp/` | File present | ☐ |
| 3 | Lifecycle policy exists | Rule `delete-temp-after-24h` | ☐ |
| 4 | POST `/api/v1/products` with URL temp | URL response goes from `temp/` → `products/` | ☐ |
| 5 | Files in `temp/` were deleted after commit | `mc ls local/shop-media/temp/` empty | ☐ |
| 6 | Files in `products/` appear | `mc ls local/shop-media/products/` has file | ☐ |
| 7 | Update product with old URL | The URL remains unchanged | ☐ |
| 8 | Update product with new temp URL | The URL changes to `products/` | ☐ |

---

## Handling common problems

### Error: `Lifecycle policy could not be set`
- Check MinIO version in docker-compose: must be `quay.io/minio/minio:RELEASE.2024-11-07T00-52-20Z` or earlier.
- Check MinIO is not running in Gateway mode (Standalone mode required).

### Error: CommitFileAsync cannot copy the file
- Check if the input temp URL has the correct format `http://localhost:9000/shop-media/temp/xxx`.
- Check if the file is still in `temp/` or has been deleted (for example, run it a second time with the old URL).
- View log of ProductService/CustomerService: `[Media] Committed: temp/xxx → products/xxx`

### Error: Image file not displayed in frontend
- Check bucket policy: must be `public-read` (GetObject for `*`).
- Check if the URL returned in the API response has the correct host `localhost:9000`.
- If running via Docker network, the URL may be different (need to use host mapping).
