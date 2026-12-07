# File Upload — Real-World Cases & Interview Questions

## 1. Cases to Handle During File Upload

### 1.1 Client-Side (Frontend) Validation

| Case | Handling |
|------|--------|
| Wrong format (pdf instead of jpg) | Check `file.type` before sending to the server |
| Exceeds size limit | Check `file.size < 5 * 1024 * 1024` (5MB) |
| Uploading too many files | Limit with `nzLimit="10"` or check `fileList.length` |
| Empty file (0 bytes) | Check `file.size > 0` |
| Filename contains special characters | Sanitize or rename with a UUID on the server |

### 1.2 Server-Side (Backend) Validation

| Case | Handling |
|------|--------|
| Spoofed Content-Type | Read the file's magic bytes to verify that it is really an image |
| Exceeds size limit | Limit `MaxRequestBodySize` in the server configuration |
| File has no extension | Reject it or assign an extension based on Content-Type |
| Uploading malicious files (script disguised as an image) | Scan on the server; do not rely only on the extension |
| Duplicate filenames | Always rename with a GUID: `{Guid.NewGuid():N}{ext}` |

### 1.3 Storage Issues

| Case | Solution |
|------|-----------|
| **Orphaned images** (uploaded but form is not submitted) | Temp folder + MinIO Lifecycle Policy that deletes automatically after 24h |
| **Old image** after updating an entity | Call `DeleteFileAsync(oldUrl)` before saving the new URL |
| **Image lost** after deleting an entity | Soft-delete the entity and keep the file, or implement cascade delete |
| File is too large for the network | Multipart upload / chunked upload (split, then reassemble) |
| CDN invalidation after updating an image | Use a new filename instead of overwriting to avoid the old cache |

### 1.4 Security

| Case | Handling |
|------|--------|
| Path traversal (`../../etc/passwd`) | Do not use the original filename; always use a GUID |
| Internal server path disclosure | Return a public URL through CDN/Storage; do not expose the filesystem |
| IDOR — accessing another person's files | Attach ownerId to metadata/DB and check permissions when downloading |
| Hotlinking (other sites embedding your images) | Use a signed URL with an expiration time |
| DDoS through continuous uploads | Apply rate limiting to the upload endpoint |

### 1.5 Performance

| Case | Solution |
|------|-----------|
| Slow upload due to a large file | Display a progress bar (track XHR `onProgress`) |
| Server congestion during uploads by many users | Upload directly from FE to S3/MinIO (presigned URL), bypassing the server |
| A 10MB original image displayed as a 100px thumbnail | Resize/compress on the server or use a CDN resize service |
| Multiple microservices need to upload files | Separate a shared **MediaService** (CommonService) |

---

## 2. Frequently Asked Interview Questions

### 2.1 Basic Questions

**Q: What is the difference between uploading a file to a server filesystem and to Object Storage (S3/MinIO)?**
> - **Filesystem**: simple and fast, but cannot scale well (tied to 1 server) and loses files when the server fails.
> - **Object Storage**: scalable, highly available, separates storage from compute, and integrates easily with a CDN.
> In production, always prefer Object Storage.

**Q: How do you prevent users from uploading malicious files (for example, a .php file disguised as .jpg)?**
> 1. Do not trust `file.name` or `Content-Type` from the client.
> 2. Read the **magic bytes** (file signature) to determine the actual file type.
> 3. Save the file with a random name (GUID), and do not preserve the original extension if it is unnecessary.
> 4. Do not allow the web server to execute files in the upload directory.

**Q: Why should you rename a file when saving it instead of keeping the original name?**
> - Prevent duplicate names from causing overwrites.
> - Prevent path traversal attacks.
> - Prevent special characters from breaking the URL or filesystem.
> - Prevent information disclosure through the filename (for example, `cv_nguyen_van_a.docx`).

---

### 2.2 Intermediate Questions

**Q: How do you handle orphan files on Object Storage?**
> There are 3 common approaches:
> 1. **Lifecycle Policy (best)**: Upload to `temp/`; Object Storage deletes the files automatically after N hours. When committing the entity, copy it to the real folder.
> 2. **Cron reconciliation job**: Periodically compare the file list in Storage with URLs in the DB and delete extra files.
> 3. **Event-Driven**: Listen for entity creation/deletion events and trigger deletion of the corresponding file through a message queue.

**Q: What is a Presigned URL? When should it be used?**
> It is a temporary, signed URL issued by Object Storage that allows the client to **upload/download directly** without going through the backend server.
> - **Use it when**: The file is large, you want to reduce the server load, or you need security (the URL expires after N minutes).
> - **Flow**: FE requests a Presigned URL from Backend → Backend creates and returns it → FE uses that URL to upload directly to S3.

**Q: How do you track upload progress (progress bar)?**
> - On the FE: use `XMLHttpRequest.upload.onprogress` or `axios` with `onUploadProgress`.
> - With the library (Angular + ng-zorro): use `nzCustomRequest` together with `item.onProgress?.({ percent })`.
> - Use streaming/chunked upload if the file is larger than a few hundred MB.

**Q: When a user updates an image (changes the thumbnail), is the old image deleted? How should it be handled?**
> The old image is **not deleted automatically** — it must be handled manually:
> 1. Before saving the new URL, get `oldUrl` from the entity in the DB.
> 2. Call `DeleteFileAsync(oldUrl)` to delete the old image from Storage.
> 3. Save the new URL in the DB.
> Note: If a CDN is used, invalidate the cache for the old URL.

---

### 2.3 Advanced Questions

**Q: How do you design a file upload system for 1 million concurrent users?**
> 1. **Presigned URL**: FE uploads directly to S3/MinIO without consuming server bandwidth.
> 2. **CDN** (CloudFront, Cloudflare): distributes files to users nearest to them geographically.
> 3. **Resize on-the-fly**: Use services such as Imgix or Lambda@Edge to resize images on demand.
> 4. **Rate limiting**: Limit the number of uploads per user per minute.
> 5. **Async processing**: After upload, place files in a queue for heavy processing (resize, virus scan) asynchronously.

**Q: What is chunked upload? When is it needed?**
> Split a large file into smaller parts (chunks), upload each chunk, and have the server reassemble them.
> - **Advantages**: It can resume after a connection loss and avoids timeouts with GB-sized files.
> - **When needed**: Files larger than 100MB or unstable network environments.
> - **Implementation**: Use the `tus` protocol, AWS S3 Multipart Upload, or implement it yourself.

**Q: Why should files not be stored in a database (BLOB)?**
> - DBs are not optimized for binary large objects → slow and RAM-intensive.
> - Database backups become enormous.
> - CDN cannot be used for files stored in the DB.
> - Horizontal scaling becomes difficult.
> ✅ Store only the **URL/path** in the DB; store the actual file in Object Storage or a separate filesystem.

---

## 3. Pattern in This Project (MicroserviceShop)

```
FE Upload image
    → POST /api/v1/media/upload
    → MediaServiceImpl.UploadFileAsync(file, folder:"products")
    → MinIO: shop-media/products/{guid}.jpg
    → Return URL

FE Submit form to create/update product
    → POST /api/v1/products { thumbnailUrl: "https://..." }
    → ProductServiceImpl saves URL to DB

Old image (during update):
    → Get oldUrl from entity
    → Call DeleteFileAsync(oldUrl) before saving the new one
```
