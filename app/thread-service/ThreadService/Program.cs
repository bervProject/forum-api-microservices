using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using OpenTelemetry.Exporter;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using ThreadService.HostedServices;
using ThreadService.Model;
using ThreadService.Repository;
using ThreadService.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
                      {
                          policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
                      });
});
builder.Services.AddHttpClient();
builder.Services.Configure<ForumApiDatabaseSettings>(builder.Configuration.GetSection("ForumApiDatabase"));
builder.Services.Configure<AuthServiceSettings>(builder.Configuration.GetSection("AuthServiceSettings"));
builder.Services.AddSingleton<IThreadRepository, ThreadRepository>();
builder.Services.AddSingleton<IUpvoteRepository, UpvoteRepository>();
builder.Services.AddSingleton<ICommentRepository, CommentRepository>();
builder.Services.AddTransient<IAuthService, AuthService>();
builder.Services.AddScoped<IThreadServices, ThreadServices>();
builder.Services.AddScoped<IUpvoteServices, UpvoteServices>();
builder.Services.AddScoped<ICommentServices, CommentServices>();
builder.Services.AddHostedService<IndexCreationService>();
builder.Services.AddOpenTelemetry()
    .WithTracing(tracerProviderBuilder =>
        tracerProviderBuilder
            .AddSource(DiagnosticsConfig.ActivitySource.Name)
            .ConfigureResource(resource => resource
                .AddService(DiagnosticsConfig.ServiceName))
            .AddHttpClientInstrumentation()
            .AddAspNetCoreInstrumentation()
            .AddJaegerExporter());
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseCors();

app.Use(async (context, next) =>
{
    context.Response.Headers.Add("trace-id", Activity.Current?.TraceId.ToString());
    await next();
});

app.MapGet("/threads", async ([FromServices] IThreadServices threadServices, [FromQuery] int limit, [FromQuery] int page) =>
{
    var paginated = new Paginated
    {
        Limit = limit,
        Page = page,
    };
    return await threadServices.GetThreads(paginated);
})
.WithName("GetThreads");

app.MapGet("/threads/{id:guid}", async ([FromServices] IThreadServices threadServices, Guid id) =>
{
    return await threadServices.GetThreadById(id);
})
.WithName("GetThreadById");

app.MapGet("/threads/search", async ([FromServices] IThreadServices threadServices, string? keyword) =>
{
    return await threadServices.SearchThreads(keyword);
})
.WithName("SearchThreads");

app.MapGet("/threads/user/{id:guid}", async ([FromServices] IThreadServices threadServices, Guid id) =>
{
    return await threadServices.GetThreadsByUserId(id);
})
.WithName("GetThreadByUserId");

app.MapPost("/threads", async ([FromServices] IThreadServices threadServices, Threads thread, HttpRequest request) =>
{
    return await threadServices.Insert(thread, request);
})
.WithName("CreateThread");

app.MapPut("/threads/{id:guid}", async ([FromServices] IThreadServices threadServices, Guid id, [FromBody] Threads thread) =>
{
    return await threadServices.Update(id, thread);
})
.WithName("UpdateThread");

app.MapDelete("/threads/{id:guid}", async ([FromServices] IThreadServices threadServices, Guid id) =>
{
    await threadServices.Delete(id);
    return Results.Ok();
})
.WithName("DeleteThread");

app.MapPost("/threads/{id:guid}/upvotes", async ([FromServices] IUpvoteServices upvoteServices, Guid id, HttpRequest request) =>
{
    return await upvoteServices.Add(id, request);
})
.WithName("UpvoteThread");

app.MapDelete("/threads/{id:guid}/upvotes", async ([FromServices] IUpvoteServices upvoteServices, Guid id, HttpRequest request) =>
{
    return await upvoteServices.Remove(id, request);
})
.WithName("RemoveThreadUpvote");

app.MapGet("/threads/popular", async ([FromServices] IUpvoteServices upvoteServices, [FromQuery] int limit, [FromQuery] int page) =>
{
    var paginated = new Paginated
    {
        Limit = limit,
        Page = page,
    };
    return await upvoteServices.GetPopular(paginated);
})
.WithName("GetPopularThreads");

app.MapPost("/threads/{id:guid}/comments", async ([FromServices] ICommentServices commentServices, Guid id, [FromBody] Comments comment, HttpRequest request) =>
{
    return await commentServices.Insert(id, comment, request);
})
.WithName("CreateComment");

app.MapGet("/threads/{id:guid}/comments", async ([FromServices] ICommentServices commentServices, Guid id, [FromQuery] int limit, [FromQuery] int page) =>
{
    var paginated = new Paginated
    {
        Limit = limit,
        Page = page,
    };
    return await commentServices.GetByThreadId(id, paginated);
})
.WithName("GetThreadComments");

app.MapDelete("/threads/{id:guid}/comments/{commentId:guid}", async ([FromServices] ICommentServices commentServices, Guid id, Guid commentId, HttpRequest request) =>
{
    return await commentServices.Delete(id, commentId, request);
})
.WithName("DeleteComment");

app.Run();

public static class DiagnosticsConfig
{
    public const string ServiceName = "ThreadService";
    public static ActivitySource ActivitySource = new ActivitySource(ServiceName);
}
