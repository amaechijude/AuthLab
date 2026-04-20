using AuthLab.Common.Data;
using AuthLab.Common.Exceptions;
using AuthLab.Features.ApiResponseFactory;
using AuthLab.Features.Auth;
using AuthLab.Features.cache;
using AuthLab.Features.Email;
using AuthLab.Features.RateLimiting;
using FluentValidation;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();
builder.Services.AddValidation();
builder.Services.AddValidatorsFromAssemblyContaining<RegisterRequestValidator>();

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

builder.Services.AddCacheFeature();
builder.Services.AddDatabaseConfig();
builder.Services.AddAuthFeature(builder.Environment.IsDevelopment());
builder.Services.AddEmailFeature();
builder.Services.AddRateLimitingFeature();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

// Middlewares

// 1 Exception HAndling
app.UseExceptionHandler();

// 2 Https redirection
app.UseHttpsRedirection();

// 3 Static files

// 4 Cookie policy

// 5 Use Routing

// 5.5 Rate Limiting
app.UseRateLimiter();

// 6 Use Authn
app.UseAuthentication();

// 7 Authz
app.UseAuthorization();

// 8 Antiforgery

// Map endpoints
app.MapAuthenticationEndpoints();

app.Run();
