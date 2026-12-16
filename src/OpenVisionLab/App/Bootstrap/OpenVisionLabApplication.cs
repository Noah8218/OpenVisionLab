// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Noah-Choi

using OpenVisionLab.Core;
using OpenVisionLab.Logging;
using System;
using System.Windows;

namespace OpenVisionLab
{
    internal sealed class OpenVisionLabApplication
    {
        private const string SingleInstanceMutexName = "OpenVisionLab";

        public int Run(string[] args)
        {
            using OpenVisionLabSingleInstanceGuard singleInstance =
                OpenVisionLabSingleInstanceGuard.TryCreate(SingleInstanceMutexName);

            if (!singleInstance.IsOwner)
            {
                // Program.Main이 언어 서비스의 데이터 폴더를 먼저 지정하므로 여기서 선택된 UI 언어를 읽을 수 있습니다.
                MessageBox.Show(
                    OpenVisionLanguageService.T("App.SingleInstance.Message"),
                    "OpenVisionLab",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return 1;
            }

            var application = Application.Current ?? new Application();
            ShutdownMode previousShutdownMode = application.ShutdownMode;
            OpenVisionStartupLoadingWindow startupLoadingWindow = null;
            ApplicationRuntimeContext runtimeContext = null;

            try
            {
                application.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                using var exceptionPolicy = OpenVisionLabUnhandledExceptionPolicy.Attach(application);

                // Record the profile's initial state before the splash can create localization files.
                runtimeContext = ApplicationRuntimeContext.CreateDefault();
                startupLoadingWindow = new OpenVisionStartupLoadingWindow();
                startupLoadingWindow.ShowReady();

                runtimeContext.Global.RestoreLastRecipe();
                runtimeContext.Global.System.ApplyLogConfig();
                OVLog.Write(
                    LogCategory.System,
                    LogLevel.Info,
                    $"Runtime data root: {AppPathService.DataRootDirectory}");
                if (!string.IsNullOrWhiteSpace(AppPathService.MigrationNotice))
                {
                    OVLog.Write(
                        LogCategory.System,
                        LogLevel.Warning,
                        AppPathService.MigrationNotice);
                }
                OVLog.Write(LogCategory.System, LogLevel.Info, $"Application ready. Version {AppVersion.VERSION}");

                var shellWindow = new OpenVisionShellHostWindow(runtimeContext);
                application.MainWindow = shellWindow;
                application.ShutdownMode = ShutdownMode.OnMainWindowClose;
                EventHandler startupContentRendered = null;
                startupContentRendered = async (_, _) =>
                {
                    shellWindow.ContentRendered -= startupContentRendered;
                    try
                    {
                        await shellWindow.StartupPreparationTask;
                    }
                    catch (Exception ex)
                    {
                        OVLog.Write(
                            LogCategory.System,
                            LogLevel.Warning,
                            "Pipeline Review startup preparation was skipped: " + ex.Message);
                    }
                    finally
                    {
                        startupLoadingWindow?.Complete();
                        startupLoadingWindow = null;
                        shellWindow.Activate();
                    }

                    if (OpenVisionTcpIntegrationExeSmoke.IsRequested(args))
                    {
                        var smokePassed = await OpenVisionTcpIntegrationExeSmoke.RunAsync(
                            shellWindow,
                            args);
                        Environment.ExitCode = smokePassed ? 0 : 1;
                        application.Shutdown(Environment.ExitCode);
                    }
                    else if (shellWindow.IsVisible && !application.Dispatcher.HasShutdownStarted)
                    {
                        shellWindow.OfferStartGuide(runtimeContext.Global.System);
                    }
                };
                shellWindow.ContentRendered += startupContentRendered;

                int exitCode = application.Run(shellWindow);

                OVLog.Write(LogCategory.System, LogLevel.Info, "Application shutdown.");
                return exitCode;
            }
            finally
            {
                startupLoadingWindow?.Complete();
                if (!application.Dispatcher.HasShutdownStarted
                    && !application.Dispatcher.HasShutdownFinished)
                {
                    application.ShutdownMode = previousShutdownMode;
                }

                // The shell view releases only resources it owns. The default
                // DisplayManager is process-scoped and is finalized here by the
                // application bootstrap after the WPF dispatcher has stopped.
                (runtimeContext?.DisplayManager as IDisposable)?.Dispose();
            }
        }

    }
}
