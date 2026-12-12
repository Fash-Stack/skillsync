using SkillSync.SharedKernel.Results;

namespace SkillSync.Payments.Application.Abstractions;

internal interface IPaymentGateway
{
    Task<Result<PaymentLink>> CreatePaymentLinkAsync(
        PaymentLinkRequest request,
        CancellationToken cancellationToken);

    bool VerifyWebhookSignature(
        byte[] rawBody,
        string? paystackSignature,
        string? legacySignature,
        DateTimeOffset nowUtc);
}
