using System.Text;
using AngleSharp.Dom;
using Ganss.Xss;
using SmartReader;

namespace Api;

public static class ArticleExtractor
{
	// A Cosmos DB document can hold 2 MB, and escaping the HTML as JSON adds to its size.
	private const int MaxContentBytes = 1024 * 1024;

	/// <summary>
	/// Returns the main content of the page, with its pictures, as HTML that is safe to render.
	/// Returns null when the page has no recognizable main content.
	/// </summary>
	public static string? Extract(ScrapedPage page)
	{
		using var reader = new Reader(page.Address.AbsoluteUri, page.Html);
		var article = reader.GetArticle();
		if (!article.IsReadable || string.IsNullOrWhiteSpace(article.Content))
			return null;

		var content = CreateSanitizer().Sanitize(article.Content, page.Address.AbsoluteUri);
		return Encoding.UTF8.GetByteCount(content) <= MaxContentBytes ? content : null;
	}

	private static HtmlSanitizer CreateSanitizer()
	{
		var sanitizer = new HtmlSanitizer();
		foreach (var tag in new[] { "form", "input", "button", "select", "option", "optgroup", "textarea" })
			sanitizer.AllowedTags.Remove(tag);
		// Without the site's stylesheet its inline styles only get in the frontend's way.
		sanitizer.AllowedAttributes.Remove("style");

		sanitizer.PostProcessNode += (_, e) =>
		{
			// Many sites refuse to serve pictures to other sites, which they recognize by the referrer.
			if (e.Node is IElement { LocalName: "img" } image)
				image.SetAttribute("referrerpolicy", "no-referrer");
		};
		return sanitizer;
	}
}
