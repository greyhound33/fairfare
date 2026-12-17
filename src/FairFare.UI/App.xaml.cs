using System.Windows;
using System.Windows.Threading;
using FairFare.BLL.Interfaces;
using FairFare.BLL.Logging;
using FairFare.BLL.Services;
using FairFare.DAL;
using FairFare.DAL.Repositories;
using FairFare.Domain.Interfaces;
using FairFare.UI.ViewModels;
using FairFare.UI.Views;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FairFare.UI;

public partial class App : Application
{
    public static IServiceProvider ServiceProvider { get; private set; } = null!;
    private IAppLogger _logger = NullAppLogger.Instance;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var serviceCollection = new ServiceCollection();
        ConfigureServices(serviceCollection);
        ServiceProvider = serviceCollection.BuildServiceProvider();

        _logger = ServiceProvider.GetRequiredService<IAppLogger>();
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;

        _logger.Info("Application starting.");

        try
        {
            using var scope = ServiceProvider.CreateScope();
            scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
            _logger.Info("Database migration completed successfully.");
        }
        catch (Exception ex)
        {
            _logger.Error("Startup database initialization failed.", ex);
            MessageBox.Show(
                "Не вдалося підключитися до бази даних. Перевірте FAIRFARE_CONNECTION у файлі .env і переконайтеся, що PostgreSQL запущено.\n\nПодробиці записано до журналу програми.",
                "FairFare",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        var mainWindow = ServiceProvider.GetRequiredService<MainWindow>();
        mainWindow.Show();
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _logger.Error("Unhandled UI exception.", e.Exception);
        MessageBox.Show(
            "Сталася неочікувана помилка. Подробиці записано до журналу програми.",
            "FairFare",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
    }

    private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        _logger.Error("Fatal unhandled domain exception.", e.ExceptionObject as Exception);
    }

    private void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<IAppLogger>(_ => new FileAppLogger());

        // DAL
        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(FairFareDb.ConnectionString));
        services.AddScoped<IEventRepository, EventRepository>();
        services.AddScoped<TripStorageService>();

        // BLL
        services.AddScoped<IEventService, EventService>();
        services.AddScoped<IFinancialService, FinancialService>();
        services.AddScoped<IRouteService, RouteService>();
        services.AddScoped<IReportService, ReportService>();

        // UI ViewModels & Views
        services.AddTransient<MainViewModel>();
        services.AddTransient<MainWindow>();
    }
}