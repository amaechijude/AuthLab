using AuthLab.Common.Data;
using AuthLab.Common.Exceptions;
using AuthLab.Features.Auth;
using AuthLab.Features.cache;
using AuthLab.Features.Email;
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

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseExceptionHandler();

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

AuthEndpoints.Map(app);

app.Run();
