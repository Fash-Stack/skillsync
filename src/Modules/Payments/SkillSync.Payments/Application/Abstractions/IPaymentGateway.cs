using SkillSync.SharedKernel.Results;

namespace SkillSync.Payments.Application.Abstractions;

internal interface IPaymentGateway
{
    Task<Result<PaymentLink>> CreatePaymentLinkAsync(
        PaymentLinkRequest request,
        CancellationToken cancellationToken);

    WebhookSignatureResult VerifyWebhookSignature(
        byte[] rawBody,
        string? paystackSignature,
        string? legacySignature,
        DateTimeOffset nowUtc);
}
