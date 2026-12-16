global using WebMS.Models.Entities;
global using WebMS;
using WebMS.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllersWithViews();
builder.Services.AddDistributedMemoryCache();
builder.Services.AddAuthentication().AddCookie();
builder.Services.AddSession();
builder.Services.AddHttpContextAccessor();
builder.Services.AddSqlServer<DB>($@"
    Data Source=(LocalDB)\MSSQLLocalDB;
    Initial Catalog=WebMSDB; 
    AttachDbFilename={builder.Environment.ContentRootPath}\DB.mdf;
");

builder.Services.AddScoped<Helper>();
builder.Services.AddScoped<AccountService>();
builder.Services.AddScoped<SeatLayoutService>();
builder.Services.AddScoped<PricingService>();
builder.Services.AddScoped<PaymentService>();
builder.Services.AddHostedService<MovieArchiveWorker>();

builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    options.SetDefaultCulture("en-MY")
           .AddSupportedCultures("en-MY")
           .AddSupportedUICultures("en-MY");
});

Stripe.StripeConfiguration.ApiKey = builder.Configuration["Stripe:SecretKey"];
Stripe.StripeConfiguration.MaxNetworkRetries = 2;

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<DB>();
    var acs = scope.ServiceProvider.GetRequiredService<AccountService>();
    await DbSeeder.SeedAsync(db, acs);
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseSession();
app.UseRequestLocalization();
app.MapDefaultControllerRoute();
app.Run();