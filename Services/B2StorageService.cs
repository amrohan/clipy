using Amazon.S3;
using Amazon.S3.Model;

namespace clipy.Services;

public class B2StorageService : IFileStorageService
{
    private readonly IAmazonS3 _s3;
    private readonly string _bucket;

    public B2StorageService(IConfiguration config)
    {
        _bucket = config["B2:BucketName"] ?? string.Empty;

        var s3Config = new AmazonS3Config
        {
            ServiceURL = config["B2:ServiceUrl"],
            ForcePathStyle = true
        };

        _s3 = new AmazonS3Client(
            config["B2:KeyId"],
            config["B2:ApplicationKey"],
            s3Config
        );
    }

    public async Task<string> UploadAsync(IFormFile file, string fileName)
    {
        await using var stream = file.OpenReadStream();

        var request = new PutObjectRequest
        {
            BucketName = _bucket,
            Key = fileName,
            InputStream = stream,
            ContentType = file.ContentType
        };

        await _s3.PutObjectAsync(request);

        return fileName;
    }

    public async Task<Stream> GetFileStreamAsync(string fileName)
    {
        var response = await _s3.GetObjectAsync(_bucket, fileName);
        return response.ResponseStream;
    }

    public async Task DeleteAsync(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName)) return;
        await _s3.DeleteObjectAsync(_bucket, fileName);
    }
}
