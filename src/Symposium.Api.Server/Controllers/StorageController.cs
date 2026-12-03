using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.StaticFiles;

namespace Symposium.Api.Server.Controllers;

[AllowAnonymous]
[Route("storage/{folder}/{name}")]
public class StorageController(IConfiguration configuration) : ControllerBase
{
    [HttpGet]
    [HttpHead]
    public IActionResult Read(string folder, string name, string? token, string? dl)
    {
        if (!TryResolve(folder, name, token, out var path)) return Forbid();
        if (!System.IO.File.Exists(path)) return NotFound();

        var types = new FileExtensionContentTypeProvider();
        types.TryGetContentType(name, out var contentType);
        contentType ??= "application/octet-stream";
        var inline = contentType is "application/pdf" or "image/png" or "image/jpeg" or
            "image/gif" or "image/webp" or "text/plain" ||
            contentType.StartsWith("video/", StringComparison.Ordinal) ||
            contentType.StartsWith("audio/", StringComparison.Ordinal);
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Content-Security-Policy"] = "sandbox";
        return PhysicalFile(path, contentType, dl == "1" || !inline ? name : null,
            enableRangeProcessing: true);
    }

    [HttpPut]
    [RequestSizeLimit(64 * 1024 * 1024)]
    public async Task<IActionResult> Upload(string folder, string name, string? token, string? u,
        CancellationToken cancellationToken)
    {
        if (u != "1" || !TryResolve(folder, name, token, out var path)) return Forbid();
        var directory = Path.GetDirectoryName(path)!;
        if (!Directory.Exists(directory)) return NotFound();
        if (System.IO.File.Exists(path)) return Conflict();

        // Download links use the same path signature as upload links. Create a
        // new file atomically so adding u=1 cannot overwrite an existing file.
        var temporary = Path.Combine(directory, ".upload-" + Guid.NewGuid().ToString("N"));
        try
        {
            await using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write,
                FileShare.None, 81920, FileOptions.Asynchronous))
            {
                await Request.Body.CopyToAsync(output, cancellationToken);
                await output.FlushAsync(cancellationToken);
            }
            System.IO.File.Move(temporary, path, overwrite: false);
            return StatusCode(StatusCodes.Status201Created);
        }
        catch (IOException) when (System.IO.File.Exists(path))
        {
            return Conflict();
        }
        finally
        {
            System.IO.File.Delete(temporary);
        }
    }

    private bool TryResolve(string folder, string name, string? token, out string path)
    {
        path = "";
        var root = configuration["storage:localRoot"];
        var key = configuration["storage:cdn:token"];
        if (string.IsNullOrEmpty(root) || !Path.IsPathFullyQualified(root) ||
            string.IsNullOrEmpty(key) || key.Length < 32 || string.IsNullOrEmpty(token) ||
            !Guid.TryParseExact(folder, "D", out _) || string.IsNullOrWhiteSpace(name) ||
            name.Length > 180 || name is "." or ".." || name.IndexOfAny(['/', '\\', '\0']) >= 0)
            return false;

        var signature = HMACSHA256.HashData(Encoding.UTF8.GetBytes(key),
            Encoding.UTF8.GetBytes($"/{folder}/{name}"));
        var expected = Convert.ToBase64String(signature).Replace('+', '-').Replace('/', '_').TrimEnd('=');
        if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected),
            Encoding.UTF8.GetBytes(token))) return false;

        path = Path.Combine(root, folder, name);
        return true;
    }
}
