using CpHub.Web.Theming;
using Microsoft.Extensions.FileProviders;
using CpHub.Contracts;
using CpHub.Infrastructure.Shared.Fakes;
using CpHub.Infrastructure.Shared.Modules;
using CpHub.Web;
using CpHub.Infrastructure.Shared;

var builder = WebApplication.CreateBuilder(args);
var theme = builder.Configuration["Ui:Theme"] ?? "Default";

// Shared plumbing (event bus, clock, files, e-mail, jobs, Codeforces) before modules register.
builder.Services.AddCpHubSharedInfrastructure(builder.Configuration);

builder.Services.AddControllersWithViews()
    .AddRazorOptions(o => o.ViewLocationExpanders.Add(new ThemeViewLocationExpander(theme)))
    .AddApplicationPart(typeof(CpHub.UiKit.Components.NavBarViewComponent).Assembly)
    .AddCpHubModules(builder.Configuration, ModuleList.All());
builder.Services.AddScoped<ILayoutSelector, LayoutSelector>();
builder.Services.AddScoped<ICurrentUser, FakeCurrentUser>(); // replaced by Identity later

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();                       // wwwroot
app.UseStaticFiles(new StaticFileOptions    // the theme's css, fonts, svg at /theme/...
{
    FileProvider = new PhysicalFileProvider(
        Path.Combine(builder.Environment.ContentRootPath, "Themes", theme)),
    RequestPath = "/theme"
});

app.UseRouting();
app.UseAuthorization();

app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();