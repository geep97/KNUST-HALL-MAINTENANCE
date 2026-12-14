using KnustHallMaintenance.Data;
using KnustHallMaintenance.Models;
using KnustHallMaintenance.Services;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();

// Up to 5 photos x 5 MB each, plus room for the rest of the form. Anything
// smaller rejects valid submissions with a bare 413 before validation runs.
const long MaxRequestBytes = 30 * 1024 * 1024;

builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = MaxRequestBytes;
});

builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = MaxRequestBytes;
});

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")
        ?? "Server=(localdb)\\MSSQLLocalDB;Database=KnustHallMaintenance;Trusted_Connection=True;TrustServerCertificate=True"
    ));

builder.Services
    .AddIdentity<ApplicationUser, IdentityRole<int>>(options =>
    {
        options.Password.RequireDigit = true;
        options.Password.RequiredLength = 6;
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireLowercase = false;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/Login";
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;

    // Students sign in with a hand-built principal that is not an Identity
    // user, so the security-stamp check would look them up in AspNetUsers,
    // fail, and sign them out every ValidationInterval. Only staff go
    // through it.
    options.Events.OnValidatePrincipal = context =>
        context.Principal?.IsInRole("Student") == true
            ? Task.CompletedTask
            : SecurityStampValidator.ValidatePrincipalAsync(context);
});

// How quickly a staff account change (deactivation, new role or hall)
// takes effect for sessions that are already signed in.
builder.Services.Configure<SecurityStampValidatorOptions>(options =>
{
    options.ValidationInterval = TimeSpan.FromMinutes(5);
});

builder.Services.AddScoped<
    IPasswordHasher<Student>,
    PasswordHasher<Student>
>();

builder.Services.AddScoped<IComplaintService, ComplaintService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IStudentService, StudentService>();
builder.Services.AddScoped<ComplaintSlaService>();
builder.Services.AddScoped<PhotoStorage>();
builder.Services.AddScoped<ReportLocationService>();
builder.Services.AddScoped<RepeatIssueService>();
builder.Services.AddScoped<InsightsService>();

builder.Services.AddScoped<
    IUserClaimsPrincipalFactory<ApplicationUser>,
    ApplicationUserClaimsPrincipalFactory>();

builder.Services.AddAuthorization();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();

app.Use(async (context, next) =>
{
    // Uploaded photos are served from wwwroot: stop browsers from
    // sniffing them as anything other than their declared image type.
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    await next();
});

app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}"
);

using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;

    var roleManager =
        services.GetRequiredService<
            RoleManager<IdentityRole<int>>
        >();

    var userManager =
        services.GetRequiredService<
            UserManager<ApplicationUser>
        >();

    await IdentitySeeder.SeedAsync(
        roleManager,
        userManager,
        app.Configuration["Seed:AdminPassword"]
    );

    var db =
        services.GetRequiredService<ApplicationDbContext>();

    var studentHasher =
        services.GetRequiredService<
            IPasswordHasher<Student>
        >();

    StudentSeeder.Seed(
        db,
        studentHasher
    );
}

app.Run();