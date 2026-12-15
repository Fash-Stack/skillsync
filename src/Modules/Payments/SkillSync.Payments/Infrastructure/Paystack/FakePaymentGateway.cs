using Microsoft.Extensions.Options;

using SkillSync.Payments.Application.Abstractions;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Payments.Infrastructure.Paystack;

internal sealed class FakePaymentGateway(IOptions<PaystackOptions> options) : IPaymentGateway
{
    public Task<Result<PaymentLink>> CreatePaymentLinkAsync(
        PaymentLinkRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return Task.FromResult(Result.Success(
            new PaymentLink(
                $"https://pay.example.test/{request.Reference}",
                request.Reference)));
    }

    public WebhookSignatureResult VerifyWebhookSignature(
        byte[] rawBody,
        string? paystackSignature,
        string? legacySignature,
        DateTimeOffset nowUtc) =>
        PaystackSignatureVerifier.Verify(
            rawBody,
            paystackSignature,
            legacySignature,
            options.Value.WebhookSigningSecret,
            options.Value.SecretKey,
            nowUtc);
}
