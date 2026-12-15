using SkillSync.Payments.Application.Abstractions;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Payments.UnitTests.Application.Fakes;

internal sealed class FakePaymentGateway : IPaymentGateway
{
    public List<PaymentLinkRequest> Requests { get; } = [];

    public DomainError? Failure { get; set; }

    public Task<Result<PaymentLink>> CreatePaymentLinkAsync(
        PaymentLinkRequest request,
        CancellationToken cancellationToken)
    {
        Requests.Add(request);

        if (Failure is not null)
        {
            return Task.FromResult(Result.Failure<PaymentLink>(Failure));
        }

        return Task.FromResult(Result.Success(
            new PaymentLink("https://pay.example/link", request.Reference)));
    }

    public WebhookSignatureResult VerifyWebhookSignature(
        byte[] rawBody,
        string? paystackSignature,
        string? legacySignature,
        DateTimeOffset nowUtc) => WebhookSignatureResult.Valid;
}
