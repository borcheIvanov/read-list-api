using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

namespace Api;

/// <param name="Html">The full HTML of the page.</param>
/// <param name="Address">Where the page was served from, after any redirects.</param>
public record ScrapedPage(string Html, Uri Address);

public interface IContentScraper
{
	/// <summary>Downloads a page. Returns null when it can't be loaded or isn't HTML.</summary>
	Task<ScrapedPage?> GetPage(Uri uri, CancellationToken ct);
}

public partial class ContentScraper(HttpClient client, ILogger<ContentScraper> logger) : IContentScraper
{
	private const long MaxPageBytes = 10 * 1024 * 1024;

	static ContentScraper()
	{
		// Adds legacy page encodings such as windows-1251.
		Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
	}

	public static void Configure(HttpClient client)
	{
		client.Timeout = TimeSpan.FromSeconds(20);
		client.MaxResponseContentBufferSize = MaxPageBytes;
		// Many sites refuse requests that don't look like they come from a browser.
		client.DefaultRequestHeaders.UserAgent.ParseAdd(
			"Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/143.0.0.0 Safari/537.36");
		client.DefaultRequestHeaders.Accept.ParseAdd("text/html,application/xhtml+xml;q=0.9,*/*;q=0.8");
		client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en-US,en;q=0.9");
	}

	/// <summary>
	/// The page content is returned to callers, so connections to private addresses are refused.
	/// The check runs on the resolved address of every connection, which also covers redirects.
	/// </summary>
	public static SocketsHttpHandler CreateHandler() => new()
	{
		AutomaticDecompression = DecompressionMethods.All,
		UseProxy = false,
		ConnectCallback = async (context, ct) =>
		{
			var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, ct);
			var allowed = addresses.Where(IsPublic).ToArray();
			if (allowed.Length == 0)
				throw new HttpRequestException($"{context.DnsEndPoint.Host} has no public address.");

			var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
			try
			{
				await socket.ConnectAsync(allowed, context.DnsEndPoint.Port, ct);
				return new NetworkStream(socket, ownsSocket: true);
			}
			catch
			{
				socket.Dispose();
				throw;
			}
		}
	};

	public async Task<ScrapedPage?> GetPage(Uri uri, CancellationToken ct)
	{
		try
		{
			using var response = await client.GetAsync(uri, ct);
			response.EnsureSuccessStatusCode();

			var contentType = response.Content.Headers.ContentType;
			if (contentType?.MediaType is not (null or "text/html" or "application/xhtml+xml"))
				return null;

			var bytes = await response.Content.ReadAsByteArrayAsync(ct);
			using var reader = new StreamReader(new MemoryStream(bytes), GetEncoding(contentType, bytes));
			return new ScrapedPage(await reader.ReadToEndAsync(ct), response.RequestMessage?.RequestUri ?? uri);
		}
		catch (Exception ex) when (!ct.IsCancellationRequested)
		{
			logger.LogWarning(ex, "Could not load {Uri}", uri);
			return null;
		}
	}

	private static Encoding GetEncoding(MediaTypeHeaderValue? contentType, byte[] bytes)
	{
		// The header wins over the page's own meta tag, which has to be near the start of the page.
		var start = Encoding.Latin1.GetString(bytes, 0, Math.Min(bytes.Length, 4096));
		var charSet = contentType?.CharSet?.Trim('"', ' ') ?? MetaCharSet().Match(start).Groups[1].Value;
		try
		{
			return Encoding.GetEncoding(charSet);
		}
		catch (ArgumentException)
		{
			return Encoding.UTF8;
		}
	}

	[GeneratedRegex("""<meta[^>]+charset\s*=\s*["']?([\w-]+)""", RegexOptions.IgnoreCase)]
	private static partial Regex MetaCharSet();

	public static bool IsPublic(IPAddress address)
	{
		if (address.IsIPv4MappedToIPv6)
			address = address.MapToIPv4();

		if (IPAddress.IsLoopback(address))
			return false;

		var b = address.GetAddressBytes();
		if (address.AddressFamily == AddressFamily.InterNetworkV6)
			return (b[0] & 0xE0) == 0x20; // 2000::/3, the only globally routed range

		return b[0] is not (0 or 10 or 127 or >= 224)
		       && !(b[0] == 100 && b[1] is >= 64 and < 128)
		       && !(b[0] == 169 && b[1] == 254)
		       && !(b[0] == 172 && b[1] is >= 16 and < 32)
		       && !(b[0] == 192 && b[1] == 168);
	}
}
