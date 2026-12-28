namespace SiloAI.Application.Shared.Features;

/// <summary>Deletes an empty workspace. Returns false when it does not exist.</summary>
public class DeleteWorkspaceCommand : IRequest<bool>
{
    public int Id { get; set; }
}
