namespace SiloAI.Application.Api.Features;

public class DeleteRagDocumentCommandHandler(AiApiContext context, ICustomerContext caller) : IRequestHandler<DeleteRagDocumentCommand, bool>
{
    public async Task<bool> Handle(DeleteRagDocumentCommand request, CancellationToken cancellationToken)
    {
        var document = await context.RagDocuments
            .Where(caller.DataScope.AddressableDocuments())
            .FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken);

        if (document is null)
            return false;

        context.RagDocuments.Remove(document);
        await context.SaveChangesAsync(cancellationToken);

        return true;
    }
}
