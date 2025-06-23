using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using GuitarTrainer.Application.Services;
using GuitarTrainer.Domain.Interfaces;
using GuitarTrainer.Domain.Services;
using GuitarTrainer.Infrastructure.BasicPitch;
using GuitarTrainer.Infrastructure.FileIO;

namespace GuitarTrainer.UI
{
    public partial class App : System.Windows.Application
    {
        private ServiceProvider? _serviceProvider;

        protected override void OnStartup(StartupEventArgs e)
        {
            var serviceCollection = new ServiceCollection();
            ConfigureServices(serviceCollection);
            _serviceProvider = serviceCollection.BuildServiceProvider();

            var mainWindow = _serviceProvider.GetRequiredService<MainWindow>();
            mainWindow.Show();

            base.OnStartup(e);
        }

        private void ConfigureServices(IServiceCollection services)
        {
            // Domain services
            services.AddSingleton<IScoringEngine, ScoringEngine>();

            // Infrastructure services
            services.AddSingleton<IAudioAnalyzer, BasicPitchAudioAnalyzer>();
            services.AddSingleton<IScoreParser, MidiScoreParser>();

            // Application services
            services.AddSingleton<PerformanceAnalysisService>();

            // UI
            services.AddTransient<MainWindow>();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            _serviceProvider?.Dispose();
            base.OnExit(e);
        }
    }
}