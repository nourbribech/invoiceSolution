using invoiceReminder.API.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllers();

// Register the DbContext with SQL Server
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// Add CORS services
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

// Add Swagger
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Use CORS middleware - MUST come first
app.UseCors("AllowAll");

// COMMENT OUT HTTPS REDIRECTION
// app.UseHttpsRedirection();

app.UseAuthorization();
app.MapControllers();

// Add explicit routing
app.UseRouting();

Console.WriteLine("?? API starting on http://localhost:7139");
Console.WriteLine("?? Swagger available at http://localhost:7139/swagger");

app.Run();