namespace SiloAI.Application.Shared.Features;

public class UpdateWorkspaceCommand : IRequest<WorkspaceDto?>
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
}
