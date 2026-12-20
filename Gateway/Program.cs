using Swashbuckle.AspNetCore.SwaggerUI;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddReverseProxy().LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));
builder.Services.AddHttpClient<SwaggerDocument>(client => client.Timeout = TimeSpan.FromSeconds(10));
var app = builder.Build();
app.UseStaticFiles();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "ВышМаркет");
    options.DocumentTitle = "ВышМаркет — API";
    options.DocExpansion(DocExpansion.List);
    options.DefaultModelsExpandDepth(-1);
    options.EnableTryItOutByDefault();
    options.InjectStylesheet("/swagger-market.css");
    options.InjectJavascript("/swagger-market.js");
});
app.MapGet("/swagger/v1/swagger.json", async (HttpContext context, SwaggerDocument swagger, CancellationToken ct) =>
{
    var user = Guid.TryParse(context.Request.Cookies["market-user"], out var saved) && saved != Guid.Empty
        ? saved : Guid.NewGuid();
    context.Response.Cookies.Append("market-user", user.ToString(), new CookieOptions
    {
        HttpOnly = false,
        IsEssential = true,
        SameSite = SameSiteMode.Lax,
        Path = "/"
    });
    context.Response.Headers.CacheControl = "no-store";
    return Results.Json(await swagger.GetAsync(user, ct));
});
app.MapGet("/", () => Results.Redirect("/swagger"));
app.MapReverseProxy();
app.Run();
