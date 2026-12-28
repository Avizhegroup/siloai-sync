namespace SiloAI.Application.Shared.Features;

public class CreateWorkspaceCommand : IRequest<WorkspaceDto>
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
}
