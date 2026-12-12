using SkillSync.Payments.Application.Abstractions;
using SkillSync.SharedKernel.Results;

namespace SkillSync.Payments.Infrastructure.Paystack;

internal sealed class FakePaymentGateway : IPaymentGateway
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

    public bool VerifyWebhookSignature(string payload, string signature) =>
        throw new NotSupportedException(
            "Webhook signature verification is provisional and will be implemented in chunk 5.");
}
