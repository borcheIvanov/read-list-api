using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class LinksController: ControllerBase
{
	private readonly ISender _sender;

	public LinksController(ISender sender)
	{
		_sender = sender;
	}
	
	[HttpGet]
	public async Task<IActionResult> GetLinks(CancellationToken cancellationToken)
	{
		var query = new GetLinksQuery("newUser");
		var result = await _sender.Send(query, cancellationToken);
		return Ok(result);
	}

	[HttpGet("{id:guid}")]
	public async Task<IActionResult> GetLink(Guid id, CancellationToken cancellationToken)
	{
		var query = new GetLinkQuery(id.ToString(), "newUser");
		var result = await _sender.Send(query, cancellationToken);
		return result is null ? NotFound() : Ok(result);
	}

	[HttpPost]
	public async Task<IActionResult> CreateLink([FromBody]CreateLinkRequest cl, CancellationToken cancellationToken)
	{
		var id = Guid.NewGuid().ToString();
		var command = new CreateLinkCommand(id, new Uri(cl.Link), "newUser");
		await _sender.Send(command, cancellationToken);
		return Ok();
	}
	
	[HttpDelete("{id:guid}")]
	public IActionResult Delete(Guid id, CancellationToken cancellationToken)
	{
		var command = new DeleteLinkCommand(id.ToString());
		_sender.Send(command, cancellationToken);
		return NoContent();
	}
	
	[HttpPatch("{id:guid}")]
	public IActionResult Archive(Guid id, CancellationToken cancellationToken)
	{
		var command = new ArchiveLinkCommand(id.ToString());
		_sender.Send(command, cancellationToken);
		return NoContent();
	}
}