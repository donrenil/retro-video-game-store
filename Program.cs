using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RetroVideoGameStore.Data;
using RetroVideoGameStore.Models;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

builder.Services.AddDatabaseDeveloperPageExceptionFilter();

builder.Services.AddDefaultIdentity<IdentityUser>(options =>
{
    options.SignIn.RequireConfirmedAccount = false;
})
.AddRoles<IdentityRole>()
.AddEntityFrameworkStores<ApplicationDbContext>();

builder.Services.AddSession();
builder.Services.AddControllersWithViews();
builder.Services.AddSingleton<IConfiguration>(builder.Configuration);

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseSession();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapRazorPages()
   .WithStaticAssets();

// Seed sample categories and products
using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

    context.Database.Migrate();

    if (!context.Categories.Any())
    {
        context.Categories.AddRange(
            new Category { Name = "Action" },
            new Category { Name = "Racing" },
            new Category { Name = "Sports" },
            new Category { Name = "Fighting" },
            new Category { Name = "Adventure" }
        );

        context.SaveChanges();
    }

    if (!context.Products.Any())
    {
        var actionCategory = context.Categories.First(c => c.Name == "Action");
        var racingCategory = context.Categories.First(c => c.Name == "Racing");
        var sportsCategory = context.Categories.First(c => c.Name == "Sports");
        var fightingCategory = context.Categories.First(c => c.Name == "Fighting");
        var adventureCategory = context.Categories.First(c => c.Name == "Adventure");

        context.Products.AddRange(
            new Product
            {
                Name = "Sonic the Hedgehog",
                Price = 24.99,
                CategoryId = actionCategory.Id
            },
            new Product
            {
                Name = "Need for Speed",
                Price = 39.99,
                CategoryId = racingCategory.Id
            },
            new Product
            {
                Name = "FIFA 98",
                Price = 19.99,
                CategoryId = sportsCategory.Id
            },
            new Product
            {
                Name = "Street Fighter II",
                Price = 34.99,
                CategoryId = fightingCategory.Id
            },
            new Product
            {
                Name = "The Legend of Zelda",
                Price = 49.99,
                CategoryId = adventureCategory.Id
            }
        );

        context.SaveChanges();
    }
}

app.Run();