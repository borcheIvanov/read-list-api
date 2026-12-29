using HtmlAgilityPack;
using MediatR;

namespace Api;

public class CreateLinkHandler(
	IRepository repository,
	IContentScraper scraper,
	ILogger<CreateLinkHandler> logger) : IRequestHandler<CreateLinkCommand>
{
	public async Task Handle(CreateLinkCommand request, CancellationToken cancellationToken)
	{
		var page = await scraper.GetPage(request.Link, cancellationToken);
		var link = new Link {
			Id = request.Id,
			UserId = request.UserId,
			Title = GetTitle(page) ?? request.Link.AbsoluteUri,
			Address = request.Link.AbsoluteUri,
			Content = GetContent(page)
		};
		await repository.Create(link, cancellationToken);
	}

	private static string? GetTitle(ScrapedPage? page)
	{
		if (page is null)
			return null;

		var htmlDocument = new HtmlDocument();
		htmlDocument.LoadHtml(page.Html);
		return htmlDocument.DocumentNode.SelectSingleNode("//head/title")?.InnerText;
	}

	private string? GetContent(ScrapedPage? page)
	{
		if (page is null)
			return null;

		try
		{
			return ArticleExtractor.Extract(page);
		}
		catch (Exception ex)
		{
			// The link is still worth saving without its content.
			logger.LogWarning(ex, "Could not extract the content of {Uri}", page.Address);
			return null;
		}
	}
}
