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
builder.Services.AddScoped<ScheduleService>();
builder.Services.AddScoped<PricingService>();

var app = builder.Build();
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseSession();
app.MapDefaultControllerRoute();
app.Run();

/* Note: Not to use (TODO: delete these comment before submit)
    app.UseRouting();
    app.UseAuthentication();
    app.UseAuthorization();
*/