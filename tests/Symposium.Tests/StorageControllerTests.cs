using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Symposium.Api.Server.Controllers;
using Xunit;

namespace Symposium.Tests;

public sealed class StorageControllerTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "symposium-storage-" + Guid.NewGuid());
    private readonly string key = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    private readonly string folder = Guid.NewGuid().ToString();

    private StorageController Controller(string body = "")
    {
        Directory.CreateDirectory(Path.Combine(root, folder));
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["storage:localRoot"] = root,
            ["storage:cdn:token"] = key
        }).Build();
        var context = new DefaultHttpContext();
        context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));
        return new StorageController(configuration) { ControllerContext = new ControllerContext { HttpContext = context } };
    }

    private string Sign(string name) => Convert.ToBase64String(HMACSHA256.HashData(
        Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes($"/{folder}/{name}")))
        .Replace('+', '-').Replace('/', '_').TrimEnd('=');

    [Fact]
    public async Task SignedUploadCanBeReadButItsTokenCannotOverwriteTheFile()
    {
        const string name = "paper.pdf";
        var token = Sign(name);
        var uploaded = await Controller("%PDF-original").Upload(folder, name, token, "1", default);
        Assert.Equal(201, Assert.IsType<StatusCodeResult>(uploaded).StatusCode);
        Assert.IsType<PhysicalFileResult>(Controller().Read(folder, name, token, null));
        Assert.IsType<ConflictResult>(await Controller("replacement").Upload(folder, name, token, "1", default));
        Assert.Equal("%PDF-original", await File.ReadAllTextAsync(Path.Combine(root, folder, name)));
        Assert.Empty(Directory.GetFiles(Path.Combine(root, folder), ".upload-*"));
    }

    [Theory]
    [InlineData("presentation.mp4", "video/mp4")]
    [InlineData("recording.mp3", "audio/mpeg")]
    public async Task MediaFilesSupportInlinePlayback(string name, string expectedType)
    {
        await Controller("media").Upload(folder, name, Sign(name), "1", default);
        var result = Assert.IsType<PhysicalFileResult>(Controller().Read(folder, name, Sign(name), null));
        Assert.Equal(expectedType, result.ContentType);
        Assert.True(string.IsNullOrEmpty(result.FileDownloadName));
        Assert.True(result.EnableRangeProcessing);
    }

    [Theory]
    [InlineData("../escape.pdf")]
    [InlineData("..")]
    [InlineData("folder\\escape.pdf")]
    public async Task SignedPathsCannotEscapeTheUploadDirectory(string name)
    {
        Assert.IsType<ForbidResult>(await Controller("data").Upload(folder, name, Sign(name), "1", default));
    }

    [Fact]
    public async Task InvalidSignatureAndMissingUploadPermissionAreRejected()
    {
        Assert.IsType<ForbidResult>(Controller().Read(folder, "paper.pdf", "invalid", null));
        Assert.IsType<ForbidResult>(await Controller("data").Upload(folder, "paper.pdf", Sign("paper.pdf"), null, default));
    }

    public void Dispose()
    {
        if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
    }
}
