namespace SiloAI.Application.Api.Features;

public class CreateCustomerCommandHandler(AiApiContext context, ICreditLedgerService ledgerService)
    : IRequestHandler<CreateCustomerCommand, CustomerDto>
{
    public async Task<CustomerDto> Handle(CreateCustomerCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new BadRequestException("نام مشتری الزامی است.");

        if (request.InitialCreditToman < 0)
            throw new BadRequestException("اعتبار اولیه نمی‌تواند منفی باشد.");

        var problem = PricingFormula.ValidateMultiplier(request.Multiplier);
        if (problem is not null)
            throw new BadRequestException(problem);

        // Every customer belongs to a workspace; without one given it joins the oldest (the Default one).
        var workspace = request.WorkspaceId is { } requestedWorkspaceId
            ? await context.Workspaces.AsNoTracking().FirstOrDefaultAsync(w => w.Id == requestedWorkspaceId, cancellationToken)
            : await context.Workspaces.AsNoTracking().OrderBy(w => w.Id).FirstOrDefaultAsync(cancellationToken);

        if (workspace is null)
            throw new BadRequestException(request.WorkspaceId.HasValue
                ? "فضای کار انتخاب‌شده یافت نشد."
                : "ابتدا یک فضای کار بسازید؛ هر مشتری باید عضو یک فضای کار باشد.");

        var customer = new Customer
        {
            Name = request.Name.Trim(),
            WorkspaceId = workspace.Id,
            StopOnInsufficientCredit = request.StopOnInsufficientCredit,
            Multiplier = request.Multiplier,
            CreatedAt = DateTime.Now
        };

        context.Customers.Add(customer);
        await context.SaveChangesAsync(cancellationToken);

        // Every customer owns exactly one ledger account from the moment of creation.
        var createdAt = DateTime.Now;

        context.LedgerAccounts.Add(new LedgerAccount
        {
            Id = Guid.NewGuid(),
            CustomerId = customer.Id,
            BalanceToman = 0,
            CreatedAt = createdAt,
            UpdatedAt = createdAt
        });

        await context.SaveChangesAsync(cancellationToken);

        var balance = 0m;

        if (request.InitialCreditToman > 0)
        {
            // The initial credit goes through the ledger so SUM(transactions) == balance.
            var outcome = await ledgerService.TopUpAsync(
                customer.Id, request.InitialCreditToman,
                reference: $"customer-create:{customer.Id}",
                description: "اعتبار اولیه",
                cancellationToken);

            if (outcome == ChargeOutcome.InsufficientBalance)
                throw new InvalidOperationException("Failed to record the initial credit of the new customer.");

            balance = request.InitialCreditToman;
        }

        return CustomerMapping.ToDto(customer, balance, workspace.Name);
    }
}
