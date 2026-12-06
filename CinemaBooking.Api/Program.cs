using System.Text.Json.Serialization;
using CinemaBooking.Api.Extensions;
using CinemaBooking.Api.Middleware;
using CinemaBooking.Api.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString =
    builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "Không tìm thấy ConnectionStrings:DefaultConnection.");

builder.Services.AddDbContext<CinemaBookingDbContext>(options =>
{
    options.UseMySql(
        connectionString,
        new MySqlServerVersion(new Version(8, 0, 44)));

    if (builder.Environment.IsDevelopment())
    {
        options.EnableDetailedErrors();
    }
});


builder.Services
    .AddControllers(options =>
    {
        options.SuppressAsyncSuffixInActionNames = false;
    })
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy =
            System.Text.Json.JsonNamingPolicy.CamelCase;

        options.JsonSerializerOptions.DictionaryKeyPolicy =
            System.Text.Json.JsonNamingPolicy.CamelCase;

        options.JsonSerializerOptions.Converters.Add(
            new JsonStringEnumConverter());
    });

builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();
builder.Services.AddProblemDetails();
builder.Services.AddFrontendCors(builder.Configuration);

var app = builder.Build();

app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint(
            "/openapi/v1.json",
            "CinemaBooking API v1");
    });

    app.MapGet(
        "/api/system/database",
        async (
            CinemaBookingDbContext db,
            CancellationToken cancellationToken) =>
        {
            if (!await db.Database.CanConnectAsync(cancellationToken))
            {
                return Results.Problem(
                    title: "Không kết nối được MySQL.",
                    statusCode: StatusCodes.Status503ServiceUnavailable);
            }

            var sampleShowtime = await db.Showtimes
                .AsNoTracking()
                .OrderBy(showtime => showtime.Id)
                .Select(showtime => new
                {
                    showtime.Id,
                    Movie = showtime.Movie.Title,
                    Room = showtime.Room.Name,
                    Cinema = showtime.Room.Cinema.Name,
                    showtime.StartTime,
                    showtime.Price
                })
                .FirstOrDefaultAsync(cancellationToken);

            return Results.Ok(new
            {
                Connected = true,
                Movies = await db.Movies.CountAsync(cancellationToken),
                Users = await db.Users.CountAsync(cancellationToken),
                Showtimes = await db.Showtimes.CountAsync(cancellationToken),
                Bookings = await db.Bookings.CountAsync(cancellationToken),
                SampleShowtime = sampleShowtime
            });
        });
}

app.UseCors(CorsExtensions.PolicyName);

// app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health");

app.Run();

public partial class Program;
