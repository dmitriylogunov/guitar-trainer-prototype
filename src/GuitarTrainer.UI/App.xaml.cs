using System;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using GuitarTrainer.Application.Services;
using GuitarTrainer.Domain.Interfaces;
using GuitarTrainer.Domain.Services;
using GuitarTrainer.Infrastructure.Audio;
using GuitarTrainer.Infrastructure.BasicPitch;
using GuitarTrainer.Infrastructure.Configuration;
using GuitarTrainer.Infrastructure.Dsp;
using GuitarTrainer.Infrastructure.Exercises;
using GuitarTrainer.Infrastructure.FileIO;

namespace GuitarTrainer.UI
{
    public partial class App : System.Windows.Application
    {
        private ServiceProvider? _serviceProvider;
        private MainWindow? _mainWindow;

        public App()
        {
            // Handle unhandled exceptions
            AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
            DispatcherUnhandledException += OnDispatcherUnhandledException;
        }

        private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            var exception = e.ExceptionObject as Exception;
            var errorMessage = $"Unhandled exception:\n{exception?.GetType().Name}: {exception?.Message}\n\nStack Trace:\n{exception?.StackTrace}";
            
            if (_mainWindow != null)
            {
                _mainWindow.LogError(errorMessage);
            }
            else
            {
                // Fallback if main window is not available
                MessageBox.Show(errorMessage, "Fatal Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void OnDispatcherUnhandledException(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
        {
            var errorMessage = $"UI Exception:\n{e.Exception.GetType().Name}: {e.Exception.Message}\n\nStack Trace:\n{e.Exception.StackTrace}";
            
            if (_mainWindow != null)
            {
                _mainWindow.LogError(errorMessage);
                e.Handled = true;
            }
            else
            {
                // Fallback if main window is not available
                MessageBox.Show(errorMessage, "UI Error", MessageBoxButton.OK, MessageBoxImage.Error);
                e.Handled = true;
            }
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            try
            {
                var serviceCollection = new ServiceCollection();
                ConfigureServices(serviceCollection);
                _serviceProvider = serviceCollection.BuildServiceProvider();

                _mainWindow = _serviceProvider.GetRequiredService<MainWindow>();
                _mainWindow.Show();

                base.OnStartup(e);
            }
            catch (Exception ex)
            {
                var errorMessage = $"Startup Error:\n{ex.GetType().Name}: {ex.Message}\n\nStack Trace:\n{ex.StackTrace}";
                
                // Always show startup errors in a message box since the main window might not be available
                MessageBox.Show(errorMessage, "Startup Error", MessageBoxButton.OK, MessageBoxImage.Error);
                Shutdown();
            }
        }

        private void ConfigureServices(IServiceCollection services)
        {
            // Domain services
            services.AddSingleton<IScoringEngine, ScoringEngine>();
            services.AddSingleton<FretboardMapper>();

            // Infrastructure services
            services.AddSingleton<IAudioAnalyzer, BasicPitchAudioAnalyzer>();
            services.AddSingleton<IAudioRecorder, NAudioRecorder>();
            services.AddSingleton<IRealtimePitchDetector, YinPitchDetector>();
            services.AddSingleton<IRealtimeChordDetector, BasicPitchChordDetector>();
            services.AddSingleton<IMetronome, NAudioMetronome>();
            
            // Configure composite score parser
            services.AddSingleton<IScoreParser>(provider =>
            {
                var compositeParser = new CompositeScoreParser();
                
                // Register individual parsers
                compositeParser.RegisterParser(new MidiScoreParser());
                compositeParser.RegisterParser(new MusicXmlScoreParser());
                // Future: compositeParser.RegisterParser(new GuitarProScoreParser());
                
                return compositeParser;
            });

            services.AddSingleton<IExerciseProvider, BuiltInExerciseProvider>();
            // Factory form so the optional directory-override parameter stays unambiguous.
            services.AddSingleton<ISettingsService>(_ => new JsonSettingsService());

            // Application services
            services.AddSingleton<PerformanceAnalysisService>();
            services.AddSingleton<PracticeSessionService>();
            services.AddSingleton<RealtimePitchMonitor>();
            services.AddSingleton<TrainingSessionService>();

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