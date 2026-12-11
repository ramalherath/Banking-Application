using BusinessWebAPI.Services;
using Microsoft.AspNetCore.Http.Features;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

const string LocalDevCors = "LocalDevCors";
builder.Services.AddCors(opt =>
{
    opt.AddPolicy(LocalDevCors, p => p
        .WithOrigins(
            "http://localhost:5000", 
            "https://localhost:5001"  
        )
        .AllowAnyHeader()
        .AllowAnyMethod());
});

builder.Services.AddHttpClient<DataClient>(c =>
{
    var baseUrl = builder.Configuration["DataService:BaseUrl"];
    if (string.IsNullOrWhiteSpace(baseUrl)) baseUrl = "http://localhost:7100";
    c.BaseAddress = new Uri(baseUrl);
});


builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = 25L * 1024 * 1024;
});

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();

app.UseCors(LocalDevCors);

app.MapControllers();
await app.RunAsync();
