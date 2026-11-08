namespace FactoryPlanner.Definitions;

public sealed class ContentReader(HttpClient httpClient) : IContentReader {
    public async Task<byte[]> ReadAsync(Uri location, int maxBytes, CancellationToken cancellationToken) {
        try {
            await using var stream = await OpenAsync(location, cancellationToken);

            return await ReadLimitedAsync(stream, location, maxBytes, cancellationToken);
        } catch (Exception exception) when (
            exception is HttpRequestException or IOException or UnauthorizedAccessException
            || (exception is TaskCanceledException && !cancellationToken.IsCancellationRequested)
        ) {
            if (exception is RepositoryUnreachableException) {
                throw;
            }

            throw new RepositoryUnreachableException(location, exception);
        }
    }

    private async Task<Stream> OpenAsync(Uri location, CancellationToken cancellationToken) {
        switch (location.Scheme) {
            case "file":
                return new FileStream(location.LocalPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            case "http" or "https":
                var response = await httpClient.GetAsync(
                    location,
                    HttpCompletionOption.ResponseHeadersRead,
                    cancellationToken
                );

                try {
                    response.EnsureSuccessStatusCode();

                    return await response.Content.ReadAsStreamAsync(cancellationToken);
                } catch {
                    response.Dispose();

                    throw;
                }
            default:
                throw new InvalidDataException($"Location scheme '{location.Scheme}' is not supported.");
        }
    }

    private static async Task<byte[]> ReadLimitedAsync(
        Stream stream,
        Uri location,
        int maxBytes,
        CancellationToken cancellationToken
    ) {
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];

        while (true) {
            var read = await stream.ReadAsync(chunk, cancellationToken);

            if (read == 0) {
                return buffer.ToArray();
            }

            if (buffer.Length + read > maxBytes) {
                throw new InvalidDataException($"'{location}' is larger than {maxBytes} bytes.");
            }

            buffer.Write(chunk, 0, read);
        }
    }
}
