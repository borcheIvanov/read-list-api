using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Api;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Tests;

public class ContentScraperTest
{
    private class StubHandler(HttpStatusCode status, byte[] body, string contentType) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var content = new ByteArrayContent(body);
            content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
            return Task.FromResult(new HttpResponseMessage(status) { Content = content, RequestMessage = request });
        }
    }

    private static Task<ScrapedPage?> GetPage(HttpStatusCode status, byte[] body, string contentType) =>
        new ContentScraper(new HttpClient(new StubHandler(status, body, contentType)), NullLogger<ContentScraper>.Instance)
            .GetPage(new Uri("https://example.com/"), CancellationToken.None);

    [Theory]
    [InlineData("text/html; charset=windows-1251")]
    [InlineData("text/html")]
    public async Task Decodes_page_from_header_or_meta_tag(string contentType)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        const string html = "<html><head><meta charset=\"windows-1251\"><title>Здраво</title></head></html>";

        var page = await GetPage(HttpStatusCode.OK, Encoding.GetEncoding(1251).GetBytes(html), contentType);

        Assert.Equal(html, page?.Html);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, "text/html")]
    [InlineData(HttpStatusCode.OK, "application/pdf")]
    public async Task Returns_nothing_for_errors_and_other_file_types(HttpStatusCode status, string contentType)
    {
        Assert.Null(await GetPage(status, "blocked"u8.ToArray(), contentType));
    }

    [Theory]
    [InlineData("http://127.0.0.1/")]
    [InlineData("http://localhost/")]
    [InlineData("http://169.254.169.254/")]
    [InlineData("http://[::1]/")]
    public async Task Refuses_private_addresses(string address)
    {
        using var client = new HttpClient(ContentScraper.CreateHandler());

        var error = await Assert.ThrowsAsync<HttpRequestException>(
            () => client.GetAsync(address, TestContext.Current.CancellationToken));

        Assert.Contains("no public address", error.ToString());
    }

    [Theory]
    [InlineData("8.8.8.8", true)]
    [InlineData("2606:4700::1111", true)]
    [InlineData("10.0.0.1", false)]
    [InlineData("172.16.0.1", false)]
    [InlineData("192.168.1.1", false)]
    [InlineData("::ffff:127.0.0.1", false)]
    [InlineData("fd00::1", false)]
    [InlineData("fe80::1", false)]
    public void Recognizes_public_addresses(string address, bool expected)
    {
        Assert.Equal(expected, ContentScraper.IsPublic(IPAddress.Parse(address)));
    }
}
