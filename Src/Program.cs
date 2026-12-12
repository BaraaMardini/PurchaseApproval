using ConnectionString;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// static Data layer reads this value (same pattern as the existing PeopleData)
connectionString._connectionString =
    builder.Configuration.GetConnectionString("PurchaseDb")
    ?? throw new InvalidOperationException("ConnectionStrings:PurchaseDb is missing.");

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();
app.MapControllers();
app.MapGet("/", () => Results.Redirect("/swagger"));
app.Run();
