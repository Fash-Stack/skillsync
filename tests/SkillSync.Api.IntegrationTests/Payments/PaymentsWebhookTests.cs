using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using SkillSync.Api.IntegrationTests.Fixtures;
using SkillSync.Payments.Domain;
using SkillSync.Payments.Infrastructure.Persistence;

namespace SkillSync.Api.IntegrationTests.Payments;

public class PaymentsWebhookTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string SigningSecret = "whsec_test_integration_secret";

    private static int _ipCounter;

    [Fact]
    public async Task Valid_charge_success_pays_the_instalment()
    {
        var planId = await SeedPlanAsync();
        var reference = NewReference();

        var response = await PostWebhookAsync(
            Payload(planId, 1, reference, amountKobo: 50000, requestedKobo: 50000),
            Sign(Payload(planId, 1, reference, amountKobo: 50000, requestedKobo: 50000)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var instalment = await GetInstalmentAsync(planId, 1);
        Assert.Equal(InstalmentStatus.Paid, instalment.Status);
        Assert.Equal(reference, instalment.ProviderReference);
        Assert.Equal(0, await CountReviewsAsync(reference));
    }

    [Fact]
    public async Task Bad_signature_is_unauthorized_and_saves_nothing()
    {
        var planId = await SeedPlanAsync();
        var reference = NewReference();
        var rawBody = Payload(planId, 1, reference, 50000, 50000);

        var response = await PostWebhookAsync(rawBody, Sign(rawBody, secret: "whsec_wrong_secret"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(InstalmentStatus.Pending, (await GetInstalmentAsync(planId, 1)).Status);
        Assert.Equal(0, await CountReviewsAsync(reference));
    }

    [Fact]
    public async Task Missing_signature_header_is_unauthorized()
    {
        var planId = await SeedPlanAsync();
        var reference = NewReference();

        var response = await PostWebhookAsync(
            Payload(planId, 1, reference, 50000, 50000),
            header: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(InstalmentStatus.Pending, (await GetInstalmentAsync(planId, 1)).Status);
    }

    [Fact]
    public async Task Old_timestamp_is_unauthorized()
    {
        var planId = await SeedPlanAsync();
        var reference = NewReference();
        var rawBody = Payload(planId, 1, reference, 50000, 50000);
        var oldTimestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - 301;

        var response = await PostWebhookAsync(rawBody, Sign(rawBody, oldTimestamp));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(InstalmentStatus.Pending, (await GetInstalmentAsync(planId, 1)).Status);
    }

    [Fact]
    public async Task Rotation_second_v1_value_is_accepted()
    {
        var planId = await SeedPlanAsync();
        var reference = NewReference();
        var rawBody = Payload(planId, 1, reference, 50000, 50000);
        var validHeader = Sign(rawBody);
        var header = validHeader.Replace(
            ",v1=whk_test:",
            $",v1=whk_old:{new string('a', 128)},v1=whk_test:", StringComparison.Ordinal);

        var response = await PostWebhookAsync(rawBody, header);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(InstalmentStatus.Paid, (await GetInstalmentAsync(planId, 1)).Status);
    }

    [Fact]
    public async Task Same_webhook_twice_pays_once()
    {
        var planId = await SeedPlanAsync();
        var reference = NewReference();
        var rawBody = Payload(planId, 1, reference, 50000, 50000);
        var header = Sign(rawBody);

        var first = await PostWebhookAsync(rawBody, header);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        var paidOnAfterFirst = (await GetInstalmentAsync(planId, 1)).PaidOn;

        var second = await PostWebhookAsync(rawBody, header);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);

        var instalment = await GetInstalmentAsync(planId, 1);
        Assert.Equal(InstalmentStatus.Paid, instalment.Status);
        Assert.Equal(paidOnAfterFirst, instalment.PaidOn);
        Assert.Equal(0, await CountReviewsAsync(reference));
    }

    [Fact]
    public async Task Same_webhook_twice_at_the_same_time_pays_once()
    {
        var planId = await SeedPlanAsync();
        var reference = NewReference();
        var rawBody = Payload(planId, 1, reference, 50000, 50000);
        var header = Sign(rawBody);

        var firstTask = PostWebhookAsync(rawBody, header);
        var secondTask = PostWebhookAsync(rawBody, header);

        var responses = await Task.WhenAll(firstTask, secondTask);
        var statuses = responses.Select(response => response.StatusCode).ToList();

        Assert.All(statuses, status => Assert.True(
            status is HttpStatusCode.OK or HttpStatusCode.ServiceUnavailable));
        Assert.Contains(HttpStatusCode.OK, statuses);

        if (statuses.Contains(HttpStatusCode.ServiceUnavailable))
        {
            var retry = await PostWebhookAsync(rawBody, header);
            Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        }

        var instalment = await GetInstalmentAsync(planId, 1);
        Assert.Equal(InstalmentStatus.Paid, instalment.Status);
        Assert.Equal(reference, instalment.ProviderReference);
        Assert.Equal(0, await CountReviewsAsync(reference));
    }

    [Fact]
    public async Task Wrong_amount_stores_a_review_row()
    {
        var planId = await SeedPlanAsync();
        var reference = NewReference();
        var rawBody = Payload(planId, 1, reference, 40000, 40000);

        var response = await PostWebhookAsync(rawBody, Sign(rawBody));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(InstalmentStatus.Pending, (await GetInstalmentAsync(planId, 1)).Status);

        var review = await GetReviewAsync(reference);
        Assert.NotNull(review);
        Assert.Equal(PaymentsErrors.PaymentAmountMismatch.Code, review!.Reason);
        Assert.Equal(400.00m, review.Amount);
        Assert.Equal(PaymentNeedsReviewStatus.Pending, review.Status);
    }

    [Fact]
    public async Task Unknown_plan_stores_a_review_row()
    {
        var reference = NewReference();
        var rawBody = Payload(Guid.NewGuid(), 1, reference, 50000, 50000);

        var response = await PostWebhookAsync(rawBody, Sign(rawBody));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var review = await GetReviewAsync(reference);
        Assert.NotNull(review);
        Assert.Equal("Payments.PlanNotFound", review!.Reason);
    }

    [Fact]
    public async Task Already_paid_instalment_stores_a_review_row()
    {
        var planId = await SeedPlanAsync();
        var firstReference = NewReference();
        var firstBody = Payload(planId, 1, firstReference, 50000, 50000);

        var firstResponse = await PostWebhookAsync(firstBody, Sign(firstBody));
        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);

        var secondReference = NewReference();
        var secondBody = Payload(planId, 1, secondReference, 50000, 50000);

        var secondResponse = await PostWebhookAsync(secondBody, Sign(secondBody));
        Assert.Equal(HttpStatusCode.OK, secondResponse.StatusCode);

        Assert.Equal(firstReference, (await GetInstalmentAsync(planId, 1)).ProviderReference);

        var review = await GetReviewAsync(secondReference);
        Assert.NotNull(review);
        Assert.Equal(PaymentsErrors.InstalmentAlreadyPaid.Code, review!.Reason);
    }

    [Fact]
    public async Task Other_event_returns_ok_and_saves_nothing()
    {
        var planId = await SeedPlanAsync();
        var reference = NewReference();
        var rawBody = Payload(planId, 1, reference, 50000, 50000, eventName: "charge.failed");

        var response = await PostWebhookAsync(rawBody, Sign(rawBody));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(InstalmentStatus.Pending, (await GetInstalmentAsync(planId, 1)).Status);
        Assert.Equal(0, await CountReviewsAsync(reference));
    }

    [Fact]
    public async Task Status_not_success_returns_ok_and_saves_nothing()
    {
        var planId = await SeedPlanAsync();
        var reference = NewReference();
        var rawBody = Payload(planId, 1, reference, 50000, 50000, status: "failed");

        var response = await PostWebhookAsync(rawBody, Sign(rawBody));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(InstalmentStatus.Pending, (await GetInstalmentAsync(planId, 1)).Status);
        Assert.Equal(0, await CountReviewsAsync(reference));
    }

    [Fact]
    public async Task Missing_metadata_returns_ok_and_saves_nothing()
    {
        var planId = await SeedPlanAsync();
        var reference = NewReference();
        var rawBody = Payload(planId, 1, reference, 50000, 50000, includeMetadata: false);

        var response = await PostWebhookAsync(rawBody, Sign(rawBody));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(InstalmentStatus.Pending, (await GetInstalmentAsync(planId, 1)).Status);
        Assert.Equal(0, await CountReviewsAsync(reference));
    }

    [Fact]
    public async Task Oversized_body_returns_413()
    {
        var rawBody = new string('x', 1_000_001);

        var response = await PostWebhookAsync(rawBody, header: null);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    [Fact]
    public async Task Fee_borne_by_customer_still_pays_the_instalment()
    {
        var planId = await SeedPlanAsync();
        var reference = NewReference();
        var rawBody = Payload(planId, 1, reference, 51500, 50000, fees: 1500);

        var response = await PostWebhookAsync(rawBody, Sign(rawBody));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(InstalmentStatus.Paid, (await GetInstalmentAsync(planId, 1)).Status);
        Assert.Equal(0, await CountReviewsAsync(reference));
    }

    [Fact]
    public async Task Partial_charge_stores_a_review_row_with_the_charged_amount()
    {
        var planId = await SeedPlanAsync();
        var reference = NewReference();
        var rawBody = Payload(planId, 1, reference, 40000, 50000);

        var response = await PostWebhookAsync(rawBody, Sign(rawBody));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(InstalmentStatus.Pending, (await GetInstalmentAsync(planId, 1)).Status);

        var review = await GetReviewAsync(reference);
        Assert.NotNull(review);
        Assert.Equal(PaymentsErrors.PaymentAmountMismatch.Code, review!.Reason);
        Assert.Equal(400.00m, review.Amount);
    }

    private static string NewReference() => $"ref-{Guid.NewGuid():N}";

    private static string NextClientIp()
    {
        var n = Interlocked.Increment(ref _ipCounter);

        return $"10.1.{n / 256}.{n % 256}";
    }

    private static string Payload(
        Guid planId,
        int instalmentNumber,
        string reference,
        long amountKobo,
        long? requestedKobo,
        string status = "success",
        string eventName = "charge.success",
        bool includeMetadata = true,
        long? fees = null)
    {
        var data = new Dictionary<string, object?>
        {
            ["status"] = status,
            ["reference"] = reference,
            ["amount"] = amountKobo,
            ["currency"] = "NGN",
            ["metadata"] = includeMetadata
                ? new Dictionary<string, object?>
                {
                    ["planId"] = planId.ToString(),
                    ["instalmentNumber"] = instalmentNumber
                }
                : new Dictionary<string, object?>()
        };

        if (requestedKobo is not null)
        {
            data["requested_amount"] = requestedKobo.Value;
        }

        if (fees is not null)
        {
            data["fees"] = fees.Value;
        }

        var root = new Dictionary<string, object?>
        {
            ["event"] = eventName,
            ["data"] = data
        };

        return JsonSerializer.Serialize(root);
    }

    private static string Sign(string rawBody, long? timestamp = null, string secret = SigningSecret)
    {
        var ts = timestamp ?? DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var bodyBytes = Encoding.UTF8.GetBytes(rawBody);
        var prefix = Encoding.UTF8.GetBytes(ts + ".");

        var payload = new byte[prefix.Length + bodyBytes.Length];

        prefix.CopyTo(payload, 0);
        bodyBytes.CopyTo(payload, prefix.Length);

        using var hmac = new HMACSHA512(Encoding.UTF8.GetBytes(secret));
        var hex = Convert.ToHexString(hmac.ComputeHash(payload)).ToLowerInvariant();

        return $"t={ts},v1=whk_test:{hex}";
    }

    private async Task<HttpResponseMessage> PostWebhookAsync(string rawBody, string? header)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("CF-Connecting-IP", NextClientIp());

        using var content = new ByteArrayContent(Encoding.UTF8.GetBytes(rawBody));
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");

        using var request = new HttpRequestMessage(HttpMethod.Post, "/webhooks/paystack")
        {
            Content = content
        };

        if (header is not null)
        {
            request.Headers.TryAddWithoutValidation("Paystack-Signature", header);
        }

        return await client.SendAsync(request);
    }

    private async Task<Guid> SeedPlanAsync()
    {
        var plan = InstalmentPlan.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Money.Create(1000m, "NGN"),
            2,
            new DateOnly(2026, 1, 1),
            new DateTimeOffset(2026, 1, 1, 10, 0, 0, TimeSpan.Zero)).Value;

        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PaymentsDbContext>();

        dbContext.InstalmentPlans.Add(plan);
        await dbContext.SaveChangesAsync();

        return plan.Id;
    }

    private async Task<Instalment> GetInstalmentAsync(Guid planId, int number)
    {
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PaymentsDbContext>();

        var plan = await dbContext.InstalmentPlans
            .AsNoTracking()
            .Include(candidate => candidate.Instalments)
            .SingleAsync(candidate => candidate.Id == planId);

        return plan.Instalments.Single(instalment => instalment.Number == number);
    }

    private async Task<PaymentNeedsReview?> GetReviewAsync(string reference)
    {
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PaymentsDbContext>();

        return await dbContext.PaymentNeedsReviews
            .AsNoTracking()
            .SingleOrDefaultAsync(review => review.Reference == reference);
    }

    private async Task<int> CountReviewsAsync(string reference)
    {
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PaymentsDbContext>();

        return await dbContext.PaymentNeedsReviews
            .AsNoTracking()
            .CountAsync(review => review.Reference == reference);
    }
}
