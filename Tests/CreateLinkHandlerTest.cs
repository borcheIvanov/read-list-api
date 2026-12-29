using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Api;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Tests;

public class CreateLinkHandlerTest
{
    private static readonly Uri Address = new("https://example.com/blog/post");

    private static async Task<Link> Create(string? html)
    {
        Link? saved = null;
        var repository = Substitute.For<IRepository>();
        await repository.Create(Arg.Do<Link>(l => saved = l), Arg.Any<CancellationToken>());
        var scraper = Substitute.For<IContentScraper>();
        scraper.GetPage(Arg.Any<Uri>(), Arg.Any<CancellationToken>())
            .Returns(html is null ? null : new ScrapedPage(html, Address));

        var handler = new CreateLinkHandler(repository, scraper, NullLogger<CreateLinkHandler>.Instance);
        await handler.Handle(new CreateLinkCommand("1", Address, "user"), CancellationToken.None);

        Assert.NotNull(saved);
        return saved;
    }

    private static string Article(string extra)
    {
        var paragraphs = string.Concat(Enumerable.Repeat(
            "<p>This is a paragraph of the article, with enough words, commas, and text to look like real content.</p>", 15));
        return $"""
            <html><head><title>the title</title></head><body>
            <nav><a href="/">Home</a><a href="/about">Site navigation</a></nav>
            <article><h2>Heading</h2>{paragraphs}{extra}{paragraphs}</article>
            <footer>Site footer</footer></body></html>
            """;
    }

    [Fact]
    public async Task Saves_title()
    {
        var link = await Create("<html><head><title>the title</title></head><body>body content</body></html>");

        Assert.Equal("the title", link.Title);
    }

    [Fact]
    public async Task Title_falls_back_to_absolute_uri()
    {
        var link = await Create("<html><head></head><body>body content</body></html>");

        Assert.Equal("https://example.com/blog/post", link.Title);
    }

    [Fact]
    public async Task Saves_main_content_with_pictures()
    {
        var link = await Create(Article("""<p><img src="/images/cat.png" alt="A cat"></p>"""));

        Assert.NotNull(link.Content);
        Assert.Contains("paragraph of the article", link.Content);
        Assert.Contains("src=\"https://example.com/images/cat.png\"", link.Content);
        Assert.Contains("referrerpolicy=\"no-referrer\"", link.Content);
        Assert.DoesNotContain("Site navigation", link.Content);
        Assert.DoesNotContain("Site footer", link.Content);
    }

    [Fact]
    public async Task Removes_scripts_from_content()
    {
        var link = await Create(Article(
            """<p>Before <img src="/cat.png" onerror="alert(1)"> <a href="javascript:alert(2)">link</a></p><script>alert(3)</script>"""));

        Assert.NotNull(link.Content);
        Assert.Contains("cat.png", link.Content);
        Assert.DoesNotContain("alert", link.Content);
    }

    [Fact]
    public async Task Leaves_out_content_too_large_to_store()
    {
        var link = await Create(Article($"<p>{new string('a', 1024 * 1024)}</p>"));

        Assert.Equal("the title", link.Title);
        Assert.Null(link.Content);
    }

    [Fact]
    public async Task Saves_link_without_content_when_page_has_no_article()
    {
        var link = await Create("<html><head><title>the title</title></head><body>body content</body></html>");

        Assert.Null(link.Content);
    }

    [Fact]
    public async Task Saves_link_when_page_cannot_be_loaded()
    {
        var link = await Create(null);

        Assert.Equal("https://example.com/blog/post", link.Title);
        Assert.Equal("https://example.com/blog/post", link.Address);
        Assert.Null(link.Content);
    }
}
