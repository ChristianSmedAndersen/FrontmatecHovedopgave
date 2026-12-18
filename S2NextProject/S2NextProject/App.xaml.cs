using System.Windows;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using S2NextProject.Data;
using S2NextProject.Repositories;
using S2NextProject.Services;
using S2NextProject.ViewModels;

namespace S2NextProject;

public partial class App : Application
{
    private ServiceProvider? _services;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .Build();

        var connectionString = configuration.GetConnectionString("Sys2000")
            ?? throw new InvalidOperationException("Connection string 'Sys2000' missing in appsettings.json.");

        var services = new ServiceCollection();
        services.AddSingleton<ISqlConnectionFactory>(new SqlConnectionFactory(connectionString));
        services.AddSingleton<ITableRepository, TableRepository>();
        services.AddSingleton<ICustomPropertyRepository, CustomPropertyRepository>();
        services.AddSingleton<ICustomDataRepository, CustomDataRepository>();
        services.AddSingleton<IDialogService, DialogService>();
        services.AddTransient<MainViewModel>();
        services.AddTransient<MainWindow>();
        _services = services.BuildServiceProvider();

        _services.GetRequiredService<MainWindow>().Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _services?.Dispose();
        base.OnExit(e);
    }
}
