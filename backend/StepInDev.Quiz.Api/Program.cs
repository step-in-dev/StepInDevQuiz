using StepInDev.Quiz.Hosting;
using StepInDev.Quiz.Infrastructure.Persistence;

var app = QuizWebHost.Create(
    args,
    QuizHostKind.Cloud,
    builder =>
    {
        builder.Services.AddOpenApi();

        var connectionString = builder.Configuration.GetConnectionString("Quiz")
            ?? throw new InvalidOperationException("Не задана строка подключения «Quiz».");

        if (builder.Environment.IsDevelopment())
        {
            builder.Services.AddSqliteQuizDbContext(connectionString);
        }
        else
        {
            builder.Services.AddPostgresQuizDbContext(connectionString);
        }
    },
    webApp =>
    {
        if (webApp.Environment.IsDevelopment())
        {
            webApp.MapOpenApi();
        }
    });

await app.RunAsync();

public partial class Program
{
    protected Program()
    {
    }
}
