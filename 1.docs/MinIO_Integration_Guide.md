# Instructions for integrating MinIO (Video, Photo Storage)

MinIO is an open source object storage system, fully compatible with the Amazon S3 API. This is the ideal solution to store static files such as images and videos for Microservices systems.

## 1. Install MinIO using Docker

Add the following configuration to your system's `docker-compose.yml` file to launch MinIO with your project:

```yaml
version: "3.8"
services:
  minio:
    image: minio/minio:latest
    container_name: shop_minio
    environment:
      MINIO_ROOT_USER: minioadmin
      MINIO_ROOT_PASSWORD: minioadmin
    ports:
      - "9000:9000" # API Port
      - "9001:9001" # Web UI Console Port
    volumes:
      - minio_data:/data
    command: server /data --console-address ":9001"

volumes:
  minio_data:
```

_Access the Web UI at: `http://localhost:9001` (User/Pass: `minioadmin` / `minioadmin`)_

## 2. Backend integration (.NET)

### Step 2.1: Install NuGet Packages

Install the Minio SDK library for the service that calls MinIO (for example, `ProductService` or a separate `MediaService`).

```bash
dotnet add package Minio
```

### Step 2.2: Configure `appsettings.json`

```json
{
  "MinioSettings": {
    "Endpoint": "localhost:9000",
    "AccessKey": "minioadmin",
    "SecretKey": "minioadmin",
    "BucketName": "shop-media",
    "UseSSL": false
  }
}
```

### Step 2.3: Register DI in `Program.cs`

```csharp
using Minio;

builder.Services.AddMinio(configureClient => configureClient
    .WithEndpoint(builder.Configuration["MinioSettings:Endpoint"])
    .WithCredentials(
        builder.Configuration["MinioSettings:AccessKey"],
        builder.Configuration["MinioSettings:SecretKey"])
    .WithSSL(builder.Configuration.GetValue<bool>("MinioSettings:UseSSL"))
    .Build());
```

### Step 2.4: Write Service Upload File

```csharp
using Minio;
using Minio.DataModel.Args;

public interface IMediaService
{
    Task<string> UploadFileAsync(IFormFile file);
}

public class MediaService : IMediaService
{
    private readonly IMinioClient _minioClient;
    private readonly string _bucketName = "shop-media";

    public MediaService(IMinioClient minioClient)
    {
        _minioClient = minioClient;
    }

    public async Task<string> UploadFileAsync(IFormFile file)
    {
        // 1. Check if the bucket exists, if not, create a new one
        var bucketExistsArgs = new BucketExistsArgs().WithBucket(_bucketName);
        var found = await _minioClient.BucketExistsAsync(bucketExistsArgs);
        if (!found)
        {
            var makeBucketArgs = new MakeBucketArgs().WithBucket(_bucketName);
            await _minioClient.MakeBucketAsync(makeBucketArgs);

            // Set bucket policy public read if you need to display images directly
            string policyJson = $@"{{""Version"":""2012-10-17"",""Statement"":[{{""Action"":[""s3:GetObject""],""Effect"":""Allow"",""Principal"":{""AWS"":[""*""]},""Resource"":[""arn:aws:s3:::{_bucketName}/*""]}}]}}";
            await _minioClient.SetPolicyAsync(new SetPolicyArgs().WithBucket(_bucketName).WithPolicy(policyJson));
        }

        // 2. Upload files
        var objectName = $"{Guid.NewGuid()}_{file.FileName}";
        using var stream = file.OpenReadStream();

        var putObjectArgs = new PutObjectArgs()
            .WithBucket(_bucketName)
            .WithObject(objectName)
            .WithStreamData(stream)
            .WithObjectSize(stream.Length)
            .WithContentType(file.ContentType);

        await _minioClient.PutObjectAsync(putObjectArgs);

        return $"http://localhost:9000/{_bucketName}/{objectName}";
    }
}
```

### Step 2.5: Write a Controller to handle Upload

```csharp
[ApiController]
[Route("api/[controller]")]
public class MediaController : ControllerBase
{
    private readonly IMediaService _mediaService;

    public MediaController(IMediaService mediaService)
    {
        _mediaService = mediaService;
    }

    [HttpPost("upload")]
    public async Task<IActionResult> Upload(IFormFile file)
    {
        if (file == null || file.Length == 0) return BadRequest("File is empty");

        var fileUrl = await _mediaService.UploadFileAsync(file);
        return Ok(new { Url = fileUrl });
    }
}
```

## 3. Frontend integration (Angular)

### HTML Template (`upload.component.html`)

```html
<div class="upload-container">
  <input
    type="file"
    (change)="onFileSelected($event)"
    accept="image/*,video/*"
  />
  <button (click)="onUpload()" [disabled]="!selectedFile">Upload</button>

  <div *ngIf="uploadedUrl">
    <p>Upload successful!</p>
    <img [src]="uploadedUrl" alt="Uploaded Image" style="max-width: 300px;" />
  </div>
</div>
```

### Typescript (`upload.component.ts`)

```typescript
import { Component } from "@angular/core";
import { HttpClient } from "@angular/common/http";

@Component({
  selector: "app-upload",
  templateUrl: "./upload.component.html",
})
export class UploadComponent {
  selectedFile: File | null = null;
  uploadedUrl: string | null = null;

  constructor(private http: HttpClient) {}

  onFileSelected(event: any): void {
    this.selectedFile = event.target.files[0];
  }

  onUpload(): void {
    if (!this.selectedFile) return;

    const formData = new FormData();
    formData.append("file", this.selectedFile);

    // Fill in the corresponding Gateway or Service backend URL
    this.http
      .post<{
        url: string;
      }>("https://localhost:5001/api/media/upload", formData)
      .subscribe({
        next: (response) => {
          this.uploadedUrl = response.url;
        },
        error: (err) => {
          console.error("Upload error:", err);
        },
      });
  }
}
```

## 4. Notes when actually implementing (Production)

- Change information `Endpoint`, `AccessKey`, `SecretKey`.
- Do not save credentials in the client app (Angular) but always authorize via Backend.
- Use Pre-Signed URL if the video/photo is private.
- Mount volumes persistently when using Docker to avoid data loss when restarting the container.
