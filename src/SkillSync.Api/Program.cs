using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using SkillSync.Worker;

using SkillSync.Api.Http;
using SkillSync.Api.Messaging;
using SkillSync.Catalogue;
using SkillSync.Identity;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "SkillSync API",
        Version = "v1",
        Description = "API documentation for SkillSync."
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter your JWT bearer token."
    });

    options.AddSecurityRequirement(document =>
        new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Bearer", document)] = []
        });
});

var jwtSecretKey = builder.Configuration["Jwt:SecretKey"]
     ?? throw new InvalidOperationException("JWT signing key is missing.");

var signingKey = Convert.FromBase64String(jwtSecretKey);

if (signingKey.Length < 32)
{
    throw new InvalidOperationException(
        "JWT signing key must contain at least 32 bytes.");
}

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(signingKey),
            RoleClaimType = "role",
            ClockSkew = TimeSpan.Zero
        };

    });

builder.Services.AddAuthorization();

builder.Services.AddIdentityModule(builder.Configuration);
builder.Services.AddCatalogueModule(builder.Configuration);
builder.Services.AddSkillSyncWorker();
builder.Services.AddCommandDecorators();

var app = builder.Build();

app.MapIdentityEndpoints(new ResultEndpointFilter());
app.MapCatalogueEndpoints(new ResultEndpointFilter());

await IdentityModule.InitializeAsync(app.Services);
await CatalogueModule.InitializeAsync(app.Services);

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.Run();

public partial class Program;
