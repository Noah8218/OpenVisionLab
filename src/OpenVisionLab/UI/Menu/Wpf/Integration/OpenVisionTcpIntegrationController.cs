using OpenVisionLab.Core.Integration;
using OpenVisionLab.Integration.Contracts;
using OpenVisionLab.Integration.Transport.Tcp;
using OpenVisionLab.Mvvm;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace OpenVisionLab
{
    internal sealed class OpenVisionTcpIntegrationController : INotifyPropertyChanged, IDisposable
    {
        internal const string SharedKeyEnvironmentVariable = "OPENVISIONLAB_TCP_SHARED_KEY";

        private readonly Dispatcher dispatcher;
        private readonly VisionToolLanguageChangeController languageChangeController;
        private readonly RelayCommand saveSettingsCommand;
        private readonly RelayCommand resetSettingsCommand;
        private readonly RelayCommand reloadKeyCommand;
        private readonly RelayCommand startCommand;
        private readonly RelayCommand stopCommand;
        private readonly RelayCommand pingCommand;
        private readonly RelayCommand refreshCommand;
        private readonly RelayCommand acknowledgeCommand;
        private readonly RelayCommand runCommand;
        private readonly RelayCommand pushCommand;
        private readonly RelayCommand pullCommand;
        private readonly object disposalSync = new object();

        private OpenVisionTcpIntegrationWindow window;
        private TwoDIntegrationTcpExchange exchange;
        private CancellationTokenSource activeOperationSource;
        private Task activeOperationTask;
        private Task disposalTask = Task.CompletedTask;
        private byte[] sessionSharedKey;
        private bool hasSessionSharedKeyInput;
        private string sessionSharedKeyError = string.Empty;
        private string localExchangeRoot;
        private string listenAddress;
        private string listenPortText;
        private string peerHost;
        private string peerPortText;
        private string validationMessageText = string.Empty;
        private string keyStatusText = string.Empty;
        private Func<string> sessionStatusTextProvider = () => string.Empty;
        private Func<string> operationStatusTextProvider = () => string.Empty;
        private string lastTransferText = string.Empty;
        private string acknowledgementStatusText = "-";
        private string resultStatusText = "-";
        private string resultOutcomeText = "-";
        private string resultRunIdText = "-";
        private string resultErrorText = "-";
        private string selectedSourceImagePath = string.Empty;
        private OpenVisionTcpIntegrationTransactionRow selectedTransaction;
        private bool isConfigurationValid;
        private bool isKeyValid;
        private bool isListening;
        private bool isBusy;
        private bool isStopping;
        private bool selectedAcknowledgementAccepted;
        private bool disposed;

        internal OpenVisionTcpIntegrationController(Dispatcher dispatcher)
        {
            this.dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            saveSettingsCommand = new RelayCommand(SaveSettings, () => CanSaveSettings);
            resetSettingsCommand = new RelayCommand(ResetSettings, () => CanEditSettings);
            reloadKeyCommand = new RelayCommand(RefreshValidation, () => CanEditSettings);
            startCommand = new RelayCommand(Start, () => CanStart);
            stopCommand = new RelayCommand(Stop, () => CanStop);
            pingCommand = new RelayCommand(Ping, () => CanUsePeer);
            refreshCommand = new RelayCommand(RefreshTransactions, () => CanUseSession);
            acknowledgeCommand = new RelayCommand(Acknowledge, () => CanAcknowledge);
            runCommand = new RelayCommand(Run, () => CanRun);
            pushCommand = new RelayCommand(Push, () => CanUseSelectedTransaction);
            pullCommand = new RelayCommand(Pull, () => CanUseSelectedTransaction);
            languageChangeController = VisionToolLanguageChangeController.Attach(RefreshLocalization);

            OpenVisionTcpIntegrationSettings settings =
                OpenVisionTcpIntegrationSettingsStore.Load(out string warning);
            ApplySettings(settings);
            SetSessionStatus(() => OpenVisionLanguageService.T("TcpIntegration.Ui.Stopped"));
            SetOperationStatus(() => string.IsNullOrWhiteSpace(warning)
                ? OpenVisionLanguageService.T("TcpIntegration.Ui.SettingsRestored")
                : warning);
            RefreshValidation();
        }

        public event PropertyChangedEventHandler PropertyChanged;

        public ObservableCollection<OpenVisionTcpIntegrationTransactionRow> Transactions { get; } =
            new ObservableCollection<OpenVisionTcpIntegrationTransactionRow>();

        public ICommand SaveSettingsCommand => saveSettingsCommand;
        public ICommand ResetSettingsCommand => resetSettingsCommand;
        public ICommand ReloadKeyCommand => reloadKeyCommand;
        public ICommand StartCommand => startCommand;
        public ICommand StopCommand => stopCommand;
        public ICommand PingCommand => pingCommand;
        public ICommand RefreshCommand => refreshCommand;
        public ICommand AcknowledgeCommand => acknowledgeCommand;
        public ICommand RunCommand => runCommand;
        public ICommand PushCommand => pushCommand;
        public ICommand PullCommand => pullCommand;

        public string WindowTitle => OpenVisionLanguageService.T("TcpIntegration.Ui.WindowTitle");
        public string ScopeText => OpenVisionLanguageService.T("TcpIntegration.Ui.Scope");
        public string SetupTitleText => OpenVisionLanguageService.T("TcpIntegration.Ui.Setup");
        public string LocalRootLabelText => OpenVisionLanguageService.T("TcpIntegration.Ui.LocalRoot");
        public string ListenAddressLabelText => OpenVisionLanguageService.T("TcpIntegration.Ui.ListenIp");
        public string ListenPortLabelText => OpenVisionLanguageService.T("TcpIntegration.Ui.ListenPort");
        public string PeerHostLabelText => OpenVisionLanguageService.T("TcpIntegration.Ui.PeerHost");
        public string PeerPortLabelText => OpenVisionLanguageService.T("TcpIntegration.Ui.PeerPort");
        public string SharedKeyLabelText => OpenVisionLanguageService.T("TcpIntegration.Ui.SharedKey");
        public string SharedKeySourceText => string.Format(System.Globalization.CultureInfo.CurrentCulture, OpenVisionLanguageService.T("TcpIntegration.Ui.SharedKeySourceFormat"), SharedKeyEnvironmentVariable);
        public string SaveText => OpenVisionLanguageService.T("TcpIntegration.Ui.Save");
        public string ResetText => OpenVisionLanguageService.T("TcpIntegration.Ui.Reset");
        public string ReloadKeyText => OpenVisionLanguageService.T("TcpIntegration.Ui.ReloadKey");
        public string StartText => OpenVisionLanguageService.T("TcpIntegration.Ui.Start");
        public string StopText => OpenVisionLanguageService.T("TcpIntegration.Ui.Stop");
        public string PingText => "Ping";
        public string InboxTitleText => OpenVisionLanguageService.T("TcpIntegration.Ui.Inbox");
        public string RefreshText => OpenVisionLanguageService.T("TcpIntegration.Ui.Refresh");
        public string AcknowledgeText => "ACK";
        public string RunText => OpenVisionLanguageService.T("TcpIntegration.Ui.Run");
        public string PushText => "Push";
        public string PullText => "Pull";
        public string ResultTitleText => OpenVisionLanguageService.T("TcpIntegration.Ui.SelectedResult");
        public string TransactionHeaderText => OpenVisionLanguageService.T("TcpIntegration.Ui.TransactionId");
        public string CreatedHeaderText => OpenVisionLanguageService.T("TcpIntegration.Ui.Created");
        public string ProducerHeaderText => OpenVisionLanguageService.T("TcpIntegration.Ui.Producer");
        public string TargetHeaderText => OpenVisionLanguageService.T("TcpIntegration.Ui.Target");
        public string AckHeaderText => "ACK";
        public string ResultHeaderText => OpenVisionLanguageService.T("TcpIntegration.Ui.Result");

        public string LocalExchangeRoot
        {
            get => localExchangeRoot;
            set => SetSetting(ref localExchangeRoot, value);
        }

        public string ListenAddress
        {
            get => listenAddress;
            set => SetSetting(ref listenAddress, value);
        }

        public string ListenPortText
        {
            get => listenPortText;
            set => SetSetting(ref listenPortText, value);
        }

        public string PeerHost
        {
            get => peerHost;
            set => SetSetting(ref peerHost, value);
        }

        public string PeerPortText
        {
            get => peerPortText;
            set => SetSetting(ref peerPortText, value);
        }

        public string ValidationMessageText
        {
            get => validationMessageText;
            private set => SetField(ref validationMessageText, value);
        }

        public string KeyStatusText
        {
            get => keyStatusText;
            private set => SetField(ref keyStatusText, value);
        }

        public string SessionStatusText => sessionStatusTextProvider();

        public string OperationStatusText
        {
            get => operationStatusTextProvider();
            private set => SetOperationStatus(() => value);
        }

        public string LastTransferText
        {
            get => lastTransferText;
            private set => SetField(ref lastTransferText, value);
        }

        public string AcknowledgementStatusText
        {
            get => acknowledgementStatusText;
            private set => SetField(ref acknowledgementStatusText, value);
        }

        public string ResultStatusText
        {
            get => resultStatusText;
            private set => SetField(ref resultStatusText, value);
        }

        public string ResultOutcomeText
        {
            get => resultOutcomeText;
            private set => SetField(ref resultOutcomeText, value);
        }

        public string ResultRunIdText
        {
            get => resultRunIdText;
            private set => SetField(ref resultRunIdText, value);
        }

        public string ResultErrorText
        {
            get => resultErrorText;
            private set => SetField(ref resultErrorText, value);
        }

        public string SourceImageTitleText => OpenVisionLanguageService.T("TcpIntegration.Ui.SourceImage");

        public string SelectedSourceImagePath
        {
            get => selectedSourceImagePath;
            private set => SetField(ref selectedSourceImagePath, value ?? string.Empty);
        }

        public OpenVisionTcpIntegrationTransactionRow SelectedTransaction
        {
            get => selectedTransaction;
            set
            {
                if (!SetField(ref selectedTransaction, value))
                {
                    return;
                }

                RefreshSelectedTransactionDetails();
                RefreshCommandState();
            }
        }

        public bool IsListening
        {
            get => isListening;
            private set
            {
                if (SetField(ref isListening, value))
                {
                    OnPropertyChanged(nameof(CanEditSettings));
                    RefreshCommandState();
                }
            }
        }

        public bool IsBusy
        {
            get => isBusy;
            private set
            {
                if (SetField(ref isBusy, value))
                {
                    OnPropertyChanged(nameof(CanEditSettings));
                    RefreshCommandState();
                }
            }
        }

        public bool CanEditSettings => !IsListening && !IsBusy && !isStopping;
        public bool CanSaveSettings => CanEditSettings && isConfigurationValid;
        public bool CanStart => CanEditSettings && isConfigurationValid && isKeyValid;
        public bool CanStop => !isStopping && (IsListening || IsBusy);
        public bool CanUseSession => IsListening && !IsBusy && !isStopping;
        public bool CanUsePeer => CanUseSession && isConfigurationValid && isKeyValid;
        public bool CanUseSelectedTransaction =>
            CanUsePeer && SelectedTransaction != null;
        public bool CanAcknowledge => CanUseSelectedTransaction
            && SelectedTransaction.IsTwoDTarget
            && !SelectedTransaction.HasAcknowledgement;
        public bool CanRun => CanUseSelectedTransaction
            && SelectedTransaction.IsTwoDTarget
            && SelectedTransaction.HasAcknowledgement
            && selectedAcknowledgementAccepted
            && !SelectedTransaction.HasResult;
        internal bool CanCloseWindow => disposed || !IsListening;
        internal bool IsWindowVisibleForTest => window?.IsVisible == true;
        internal OpenVisionTcpIntegrationWindow WindowForSmoke => window;

        internal void SetSessionSharedKey(string encoded)
        {
            byte[] previous = sessionSharedKey;
            sessionSharedKey = null;
            if (previous != null)
            {
                CryptographicOperations.ZeroMemory(previous);
            }

            string candidate = encoded ?? string.Empty;
            hasSessionSharedKeyInput = !string.IsNullOrWhiteSpace(candidate);
            sessionSharedKeyError = string.Empty;
            if (hasSessionSharedKeyInput)
            {
                try
                {
                    sessionSharedKey = DecodeSharedKey(candidate);
                }
                catch (Exception exception)
                {
                    sessionSharedKeyError = exception.GetBaseException().Message;
                }
            }

            RefreshValidation();
        }

        internal void Show(Window owner)
        {
            ThrowIfDisposed();
            RefreshValidation();
            if (window == null)
            {
                window = new OpenVisionTcpIntegrationWindow(this);
                if (owner != null && owner != window)
                {
                    window.Owner = owner;
                }

                window.Show();
                return;
            }

            if (!window.IsVisible)
            {
                window.Show();
            }

            if (window.WindowState == WindowState.Minimized)
            {
                window.WindowState = WindowState.Normal;
            }

            window.Activate();
        }

        internal void OnWindowClosed(OpenVisionTcpIntegrationWindow closedWindow)
        {
            if (ReferenceEquals(window, closedWindow))
            {
                window = null;
            }
        }

        internal void ReportStopRequiredBeforeClose()
        {
            SetOperationStatus(() => OpenVisionLanguageService.T("TcpIntegration.Ui.StopBeforeClose"));
        }

        internal Task StartAsync()
        {
            Func<string> error = null;
            if (!CanStart || !TryValidateSettings(out ValidatedSettings settings, out error))
            {
                SetOperationStatus(error ?? (() => OpenVisionLanguageService.T("TcpIntegration.Ui.CheckSettings")));
                return Task.CompletedTask;
            }

            return RunOperationAsync(() => OpenVisionLanguageService.T("TcpIntegration.Ui.Start"), async cancellationToken =>
            {
                byte[] key = ReadSharedKey();
                TwoDIntegrationTcpExchange candidate = null;
                try
                {
                    candidate = new TwoDIntegrationTcpExchange(
                        settings.LocalRoot,
                        settings.ListenAddress,
                        settings.ListenPort,
                        key);
                    candidate.RequestCompleted += OnRequestCompleted;
                    await candidate.StartAsync(cancellationToken);
                    exchange = candidate;
                    candidate = null;
                    IsListening = true;
                    string listenEndpoint = string.Format("{0}:{1}", settings.ListenAddress, settings.ListenPort);
                    SetSessionStatus(() => string.Format(
                        OpenVisionLanguageService.T("TcpIntegration.Ui.ListeningFormat"),
                        listenEndpoint));
                    SetOperationStatus(() => OpenVisionLanguageService.T("TcpIntegration.Ui.ListeningStarted"));
                    RefreshTransactionsCore(null);
                }
                finally
                {
                    CryptographicOperations.ZeroMemory(key);
                    if (candidate != null)
                    {
                        candidate.RequestCompleted -= OnRequestCompleted;
                        await candidate.DisposeAsync();
                    }
                }
            });
        }

        internal async Task StopAsync()
        {
            if (!CanStop)
            {
                return;
            }

            isStopping = true;
            RefreshCommandState();
            activeOperationSource?.Cancel();
            Task operation = activeOperationTask;
            if (operation != null)
            {
                try
                {
                    await operation;
                }
                catch
                {
                }
            }

            TwoDIntegrationTcpExchange current = exchange;
            exchange = null;
            try
            {
                if (current != null)
                {
                    current.RequestCompleted -= OnRequestCompleted;
                    await current.StopAsync();
                    await current.DisposeAsync();
                }

                IsListening = false;
                SetSessionStatus(() => OpenVisionLanguageService.T("TcpIntegration.Ui.Stopped"));
                SetOperationStatus(() => OpenVisionLanguageService.T("TcpIntegration.Ui.ListeningStopped"));
            }
            catch (Exception exception)
            {
                IsListening = false;
                SetSessionStatus(() => OpenVisionLanguageService.T("TcpIntegration.Ui.StopError"));
                OperationStatusText = exception.GetBaseException().Message;
            }
            finally
            {
                isStopping = false;
                RefreshCommandState();
            }
        }

        internal Task PingAsync() => RunSessionOperationAsync(
            () => "Ping",
            async (current, transaction, peer, cancellationToken) =>
            {
                TcpIntegrationTransferReceipt receipt = await current.PingPeerAsync(peer, cancellationToken);
                ApplyReceipt(receipt);
                OperationStatusText = "Ping OK · " + receipt.PeerApplicationId;
            },
            requireSelection: false);

        internal Task PushAsync() => RunSessionOperationAsync(
            () => "Push",
            async (current, transaction, peer, cancellationToken) =>
            {
                TcpIntegrationTransferReceipt receipt = await current.PushTransactionAsync(
                    peer,
                    transaction.TransactionId,
                    cancellationToken);
                ApplyReceipt(receipt);
                SetOperationStatus(() => OpenVisionLanguageService.T("TcpIntegration.Ui.PushComplete"));
            },
            requireSelection: true);

        internal Task PullAsync() => RunSessionOperationAsync(
            () => "Pull",
            async (current, transaction, peer, cancellationToken) =>
            {
                TcpIntegrationTransferReceipt receipt = await current.PullTransactionAsync(
                    peer,
                    transaction.TransactionId,
                    cancellationToken);
                ApplyReceipt(receipt);
                RefreshTransactionsCore(transaction.TransactionId);
                SetOperationStatus(() => OpenVisionLanguageService.T("TcpIntegration.Ui.PullComplete"));
            },
            requireSelection: true);

        internal Task AcknowledgeAsync() => RunSessionOperationAsync(
            () => "ACK",
            (current, transaction, peer, cancellationToken) =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                current.AcknowledgeHandoff(transaction.TransactionId);
                RefreshTransactionsCore(transaction.TransactionId);
                SetOperationStatus(() => OpenVisionLanguageService.T("TcpIntegration.Ui.AckCreated"));
                return Task.CompletedTask;
            },
            requireSelection: true);

        internal Task RunInspectionAsync() => RunInspectionAsync(preInspectionDelayMilliseconds: 0);

        internal Task RunInspectionAsync(int preInspectionDelayMilliseconds) => RunSessionOperationAsync(
            () => OpenVisionLanguageService.T("TcpIntegration.Ui.Run"),
            async (current, transaction, peer, cancellationToken) =>
            {
                IntegrationResultV2 result = await current.RunAcceptedHandoffAsync(
                    transaction.TransactionId,
                    stepTimeoutMilliseconds: 60000,
                    preInspectionDelayMilliseconds,
                    cancellationToken);
                ApplyResult(result);
                RefreshTransactionsCore(transaction.TransactionId);
                SetOperationStatus(() => OpenVisionLanguageService.T("TcpIntegration.Ui.InspectionComplete"));
            },
            requireSelection: true);

        internal void RefreshTransactions()
        {
            if (!CanUseSession)
            {
                return;
            }

            try
            {
                RefreshTransactionsCore(SelectedTransaction?.TransactionId);
                SetOperationStatus(() => OpenVisionLanguageService.T("TcpIntegration.Ui.ListRefreshed"));
            }
            catch (Exception exception)
            {
                OperationStatusText = exception.GetBaseException().Message;
            }
        }

        public void Dispose()
        {
            TwoDIntegrationTcpExchange current;
            Task operation;
            CancellationTokenSource operationSource;
            lock (disposalSync)
            {
                if (disposed)
                {
                    return;
                }

                disposed = true;
                operationSource = activeOperationSource;
                operation = activeOperationTask;
                current = exchange;
                exchange = null;
                disposalTask = DisposeExchangeAfterOperationAsync(operation, current);
            }

            languageChangeController.Dispose();
            operationSource?.Cancel();
            if (current != null)
            {
                current.RequestCompleted -= OnRequestCompleted;
            }

            IsListening = false;
            if (sessionSharedKey != null)
            {
                CryptographicOperations.ZeroMemory(sessionSharedKey);
                sessionSharedKey = null;
            }
            hasSessionSharedKeyInput = false;
            OpenVisionTcpIntegrationWindow currentWindow = window;
            window = null;
            currentWindow?.Close();
        }

        public async Task DisposeAsync()
        {
            Dispose();
            Task completion;
            lock (disposalSync)
            {
                completion = disposalTask;
            }

            await completion.ConfigureAwait(false);
        }

        private async Task DisposeExchangeAfterOperationAsync(
            Task operation,
            TwoDIntegrationTcpExchange current)
        {
            try
            {
                if (operation != null)
                {
                    try
                    {
                        await operation.ConfigureAwait(false);
                    }
                    catch
                    {
                    }
                }

                if (current != null)
                {
                    try
                    {
                        await current.StopAsync().ConfigureAwait(false);
                    }
                    catch
                    {
                    }

                    try
                    {
                        await current.DisposeAsync().ConfigureAwait(false);
                    }
                    catch
                    {
                    }
                }
            }
            finally
            {
                lock (disposalSync)
                {
                    if (ReferenceEquals(activeOperationSource, null) || activeOperationTask == null)
                    {
                        activeOperationSource?.Dispose();
                        activeOperationSource = null;
                    }
                }
            }
        }

        private Task RunSessionOperationAsync(
            Func<string> operationName,
            Func<TwoDIntegrationTcpExchange, OpenVisionTcpIntegrationTransactionRow, TcpIntegrationEndpoint, CancellationToken, Task> operation,
            bool requireSelection)
        {
            if (!CanUsePeer || (requireSelection && !CanUseSelectedTransaction))
            {
                return Task.CompletedTask;
            }

            TwoDIntegrationTcpExchange current = exchange;
            OpenVisionTcpIntegrationTransactionRow transaction = SelectedTransaction;
            if (!TryValidateSettings(out ValidatedSettings settings, out Func<string> error))
            {
                SetOperationStatus(error);
                return Task.CompletedTask;
            }

            return RunOperationAsync(
                operationName,
                cancellationToken => operation(current, transaction, settings.Peer, cancellationToken));
        }

        private async Task RunOperationAsync(Func<string> operationName, Func<CancellationToken, Task> operation)
        {
            CancellationTokenSource source = new CancellationTokenSource();
            Task task = Task.CompletedTask;
            bool started = false;
            try
            {
                lock (disposalSync)
                {
                    if (IsBusy || disposed)
                    {
                        return;
                    }

                    activeOperationSource = source;
                    IsBusy = true;
                    SetOperationStatus(() => operationName() + "...");
                    started = true;
                    task = operation(source.Token) ?? Task.CompletedTask;
                    activeOperationTask = task;
                }

                await task;
            }
            catch (OperationCanceledException)
            {
                SetOperationStatus(() => OpenVisionLanguageService.T("TcpIntegration.Ui.Cancelled"));
            }
            catch (Exception exception)
            {
                OperationStatusText = exception.GetBaseException().Message;
            }
            finally
            {
                if (!started)
                {
                    source.Dispose();
                }
                else
                {
                    if (ReferenceEquals(activeOperationSource, source))
                    {
                        activeOperationSource = null;
                    }

                    if (ReferenceEquals(activeOperationTask, task))
                    {
                        activeOperationTask = null;
                    }

                    source.Dispose();
                    IsBusy = false;
                }
            }
        }

        private void SaveSettings()
        {
            if (!TryValidateSettings(out ValidatedSettings settings, out Func<string> error))
            {
                SetOperationStatus(error);
                return;
            }

            try
            {
                OpenVisionTcpIntegrationSettings saved = new OpenVisionTcpIntegrationSettings
                {
                    SchemaVersion = OpenVisionTcpIntegrationSettings.CurrentSchemaVersion,
                    LocalExchangeRoot = settings.LocalRoot,
                    ListenAddress = settings.ListenAddress.ToString(),
                    ListenPort = settings.ListenPort,
                    PeerHost = settings.Peer.Host,
                    PeerPort = settings.Peer.Port
                };
                OpenVisionTcpIntegrationSettingsStore.Save(saved);
                ApplySettings(saved);
                SetOperationStatus(() => OpenVisionLanguageService.T("TcpIntegration.Ui.SettingsSaved"));
            }
            catch (Exception exception)
            {
                OperationStatusText = exception.GetBaseException().Message;
            }
        }

        private void ResetSettings()
        {
            try
            {
                OpenVisionTcpIntegrationSettings defaults = OpenVisionTcpIntegrationSettings.CreateDefault();
                OpenVisionTcpIntegrationSettingsStore.Save(defaults);
                ApplySettings(defaults);
                Transactions.Clear();
                SelectedTransaction = null;
                RefreshValidation();
                SetOperationStatus(() => OpenVisionLanguageService.T("TcpIntegration.Ui.SettingsReset"));
            }
            catch (Exception exception)
            {
                OperationStatusText = exception.GetBaseException().Message;
            }
        }

        private void ApplySettings(OpenVisionTcpIntegrationSettings settings)
        {
            localExchangeRoot = settings.LocalExchangeRoot ?? string.Empty;
            listenAddress = settings.ListenAddress ?? string.Empty;
            listenPortText = settings.ListenPort.ToString(System.Globalization.CultureInfo.InvariantCulture);
            peerHost = settings.PeerHost ?? string.Empty;
            peerPortText = settings.PeerPort.ToString(System.Globalization.CultureInfo.InvariantCulture);
            OnPropertyChanged(nameof(LocalExchangeRoot));
            OnPropertyChanged(nameof(ListenAddress));
            OnPropertyChanged(nameof(ListenPortText));
            OnPropertyChanged(nameof(PeerHost));
            OnPropertyChanged(nameof(PeerPortText));
        }

        private void RefreshValidation()
        {
            isConfigurationValid = TryValidateSettings(out _, out Func<string> configurationError);
            ValidationMessageText = configurationError();
            byte[] key = null;
            try
            {
                key = ReadSharedKey();
                isKeyValid = true;
                KeyStatusText = hasSessionSharedKeyInput
                    ? OpenVisionLanguageService.T("TcpIntegration.Ui.SessionKeyReady")
                    : OpenVisionLanguageService.T("TcpIntegration.Ui.EnvironmentKeyReady");
            }
            catch (Exception exception)
            {
                isKeyValid = false;
                KeyStatusText = exception.GetBaseException().Message;
            }
            finally
            {
                if (key != null)
                {
                    CryptographicOperations.ZeroMemory(key);
                }
            }

            OnPropertyChanged(nameof(CanSaveSettings));
            OnPropertyChanged(nameof(CanStart));
            RefreshCommandState();
        }

        private bool TryValidateSettings(out ValidatedSettings settings, out Func<string> error)
        {
            settings = null;
            error = () => string.Empty;
            string root;
            try
            {
                string candidate = (LocalExchangeRoot ?? string.Empty).Trim().Trim('"');
                if (!Path.IsPathFullyQualified(candidate) || candidate.StartsWith("\\\\", StringComparison.Ordinal))
                {
                    error = () => OpenVisionLanguageService.T("TcpIntegration.Ui.InvalidRoot");
                    return false;
                }

                root = Path.GetFullPath(candidate);
            }
            catch (Exception exception)
            {
                string message = exception.GetBaseException().Message;
                error = () => message;
                return false;
            }

            if (!IPAddress.TryParse((ListenAddress ?? string.Empty).Trim(), out IPAddress ipAddress))
            {
                error = () => OpenVisionLanguageService.T("TcpIntegration.Ui.InvalidListenIp");
                return false;
            }

            if (!TryParsePort(ListenPortText, out int listenPort))
            {
                error = () => OpenVisionLanguageService.T("TcpIntegration.Ui.InvalidListenPort");
                return false;
            }

            string host = (PeerHost ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(host))
            {
                error = () => OpenVisionLanguageService.T("TcpIntegration.Ui.PeerHostRequired");
                return false;
            }

            if (!TryParsePort(PeerPortText, out int peerPort))
            {
                error = () => OpenVisionLanguageService.T("TcpIntegration.Ui.InvalidPeerPort");
                return false;
            }

            settings = new ValidatedSettings(root, ipAddress, listenPort, new TcpIntegrationEndpoint(host, peerPort));
            return true;
        }

        private static bool TryParsePort(string text, out int port) =>
            int.TryParse(
                text,
                System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture,
                out port)
            && port >= 1
            && port <= 65535;

        private byte[] ReadSharedKey()
        {
            if (hasSessionSharedKeyInput)
            {
                if (sessionSharedKey == null)
                {
                    throw new InvalidOperationException(string.IsNullOrWhiteSpace(sessionSharedKeyError)
                        ? "The session shared key is invalid."
                        : sessionSharedKeyError);
                }

                return sessionSharedKey.ToArray();
            }

            string encoded = Environment.GetEnvironmentVariable(SharedKeyEnvironmentVariable)
                ?? Environment.GetEnvironmentVariable(SharedKeyEnvironmentVariable, EnvironmentVariableTarget.User)
                ?? Environment.GetEnvironmentVariable(SharedKeyEnvironmentVariable, EnvironmentVariableTarget.Machine);
            if (string.IsNullOrWhiteSpace(encoded))
            {
                throw new InvalidOperationException(
                    SharedKeyEnvironmentVariable + " is required (Base64, 32+ bytes)." );
            }

            return DecodeSharedKey(encoded);
        }

        private static byte[] DecodeSharedKey(string encoded)
        {
            try
            {
                byte[] key = Convert.FromBase64String((encoded ?? string.Empty).Trim());
                if (key.Length < 32)
                {
                    CryptographicOperations.ZeroMemory(key);
                    throw new FormatException("The decoded shared key must contain at least 32 bytes.");
                }

                return key;
            }
            catch (FormatException exception)
            {
                throw new InvalidOperationException(
                    "The shared key must be Base64 and decode to at least 32 bytes.",
                    exception);
            }
        }

        private void RefreshTransactionsCore(Guid? transactionToSelect)
        {
            if (exchange == null)
            {
                return;
            }

            Guid? selectedId = transactionToSelect ?? SelectedTransaction?.TransactionId;
            IReadOnlyList<TwoDIntegrationTransactionSummary> summaries = exchange.DiscoverHandoffs();
            Transactions.Clear();
            foreach (TwoDIntegrationTransactionSummary summary in summaries)
            {
                Transactions.Add(new OpenVisionTcpIntegrationTransactionRow(summary));
            }

            SelectedTransaction = selectedId.HasValue
                ? Transactions.FirstOrDefault(item => item.TransactionId == selectedId.Value)
                : Transactions.FirstOrDefault();
        }

        private void RefreshSelectedTransactionDetails()
        {
            SelectedSourceImagePath = string.Empty;
            selectedAcknowledgementAccepted = false;
            AcknowledgementStatusText = "-";
            ResultStatusText = "-";
            ResultOutcomeText = "-";
            ResultRunIdText = "-";
            ResultErrorText = "-";
            if (SelectedTransaction == null || exchange == null)
            {
                return;
            }

            try
            {
                SelectedSourceImagePath = ResolveSelectedSourceImagePath();
                if (SelectedTransaction.HasAcknowledgement)
                {
                    IntegrationAcknowledgementV2 acknowledgement =
                        exchange.ReadAcknowledgement(SelectedTransaction.TransactionId);
                    AcknowledgementStatusText = acknowledgement.Status.ToString();
                    selectedAcknowledgementAccepted =
                        acknowledgement.Status == IntegrationAcknowledgementStatus.Accepted;
                }

                if (SelectedTransaction.HasResult)
                {
                    ApplyResult(exchange.ReadResult(SelectedTransaction.TransactionId));
                }
            }
            catch (Exception exception)
            {
                ResultErrorText = exception.GetBaseException().Message;
            }
        }

        private string ResolveSelectedSourceImagePath()
        {
            if (!SelectedTransaction.IsTwoDTarget || exchange == null)
            {
                return string.Empty;
            }

            try
            {
                IntegrationHandoffV2 handoff = exchange.ReadHandoff(SelectedTransaction.TransactionId);
                IntegrationArtifactReference source = handoff.Context.Artifacts.SingleOrDefault(artifact =>
                    string.Equals(artifact.Role, IntegrationArtifactRoles.InspectionSource, StringComparison.Ordinal));
                if (source == null)
                {
                    return string.Empty;
                }

                string transactionRoot = Path.Combine(
                    exchange.LocalExchangeRoot,
                    IntegrationTransactionLayout.TransactionsDirectoryName,
                    SelectedTransaction.TransactionId.ToString("D"));
                string fullRoot = Path.GetFullPath(transactionRoot)
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                    + Path.DirectorySeparatorChar;
                string fullPath = Path.GetFullPath(Path.Combine(
                    transactionRoot,
                    source.RelativePath.Replace('/', Path.DirectorySeparatorChar)));
                return fullPath.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase)
                    && File.Exists(fullPath)
                    ? fullPath
                    : string.Empty;
            }
            catch (Exception exception) when (exception is IOException
                or UnauthorizedAccessException
                or ArgumentException
                or InvalidOperationException
                or IntegrationContractException)
            {
                return string.Empty;
            }
        }

        private void ApplyResult(IntegrationResultV2 result)
        {
            ResultStatusText = result.Status.ToString();
            ResultOutcomeText = result.Outcome.ToString();
            ResultRunIdText = string.IsNullOrWhiteSpace(result.RunId) ? "-" : result.RunId;
            ResultErrorText = result.Error == null
                ? "-"
                : result.Error.Code + " · " + result.Error.Message;
        }

        private void ApplyReceipt(TcpIntegrationTransferReceipt receipt)
        {
            LastTransferText = string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                "{0} · Peer={1} · Files={2} · Bytes={3} · Idempotent={4}",
                receipt.Operation,
                receipt.PeerApplicationId,
                receipt.FilesTransferred,
                receipt.BytesTransferred,
                receipt.Idempotent);
        }

        private void OnRequestCompleted(TcpIntegrationTransferReceipt receipt)
        {
            if (disposed || dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished)
            {
                return;
            }

            try
            {
                dispatcher.BeginInvoke(new Action(() =>
                {
                    if (disposed || exchange == null)
                    {
                        return;
                    }

                    ApplyReceipt(receipt);
                    try
                    {
                        RefreshTransactionsCore(receipt.TransactionId);
                        SetOperationStatus(() => OpenVisionLanguageService.T("TcpIntegration.Ui.RequestReceived"));
                    }
                    catch (Exception exception)
                    {
                        OperationStatusText = exception.GetBaseException().Message;
                    }
                }));
            }
            catch (InvalidOperationException)
                when (dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished || disposed)
            {
            }
        }

        private void SetSetting(ref string field, string value, [CallerMemberName] string propertyName = null)
        {
            if (!SetField(ref field, value ?? string.Empty, propertyName))
            {
                return;
            }

            if (!IsListening)
            {
                Transactions.Clear();
                SelectedTransaction = null;
            }

            RefreshValidation();
        }

        private bool SetField<T>(ref T field, T value, [CallerMemberName] string propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value))
            {
                return false;
            }

            field = value;
            OnPropertyChanged(propertyName);
            return true;
        }

        private void RefreshCommandState()
        {
            saveSettingsCommand?.RaiseCanExecuteChanged();
            resetSettingsCommand?.RaiseCanExecuteChanged();
            reloadKeyCommand?.RaiseCanExecuteChanged();
            startCommand?.RaiseCanExecuteChanged();
            stopCommand?.RaiseCanExecuteChanged();
            pingCommand?.RaiseCanExecuteChanged();
            refreshCommand?.RaiseCanExecuteChanged();
            acknowledgeCommand?.RaiseCanExecuteChanged();
            runCommand?.RaiseCanExecuteChanged();
            pushCommand?.RaiseCanExecuteChanged();
            pullCommand?.RaiseCanExecuteChanged();
            OnPropertyChanged(nameof(CanEditSettings));
            OnPropertyChanged(nameof(CanSaveSettings));
            OnPropertyChanged(nameof(CanStart));
            OnPropertyChanged(nameof(CanStop));
            OnPropertyChanged(nameof(CanUseSession));
            OnPropertyChanged(nameof(CanUsePeer));
            OnPropertyChanged(nameof(CanUseSelectedTransaction));
            OnPropertyChanged(nameof(CanAcknowledge));
            OnPropertyChanged(nameof(CanRun));
        }

        private void RefreshLocalization()
        {
            OnPropertyChanged(string.Empty);
            foreach (OpenVisionTcpIntegrationTransactionRow row in Transactions)
                row.RefreshLocalization();
            RefreshValidation();
        }

        private void SetOperationStatus(Func<string> textProvider)
        {
            operationStatusTextProvider = textProvider;
            OnPropertyChanged(nameof(OperationStatusText));
        }

        private void SetSessionStatus(Func<string> textProvider)
        {
            sessionStatusTextProvider = textProvider;
            OnPropertyChanged(nameof(SessionStatusText));
        }


        private async void Start() => await StartAsync();
        private async void Stop() => await StopAsync();
        private async void Ping() => await PingAsync();
        private async void Acknowledge() => await AcknowledgeAsync();
        private async void Run() => await RunInspectionAsync();
        private async void Push() => await PushAsync();
        private async void Pull() => await PullAsync();

        private void OnPropertyChanged([CallerMemberName] string propertyName = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

        private void ThrowIfDisposed()
        {
            if (disposed)
            {
                throw new ObjectDisposedException(nameof(OpenVisionTcpIntegrationController));
            }
        }

        private sealed record ValidatedSettings(
            string LocalRoot,
            IPAddress ListenAddress,
            int ListenPort,
            TcpIntegrationEndpoint Peer);
    }

    internal sealed class OpenVisionTcpIntegrationTransactionRow : INotifyPropertyChanged
    {
        public OpenVisionTcpIntegrationTransactionRow(TwoDIntegrationTransactionSummary summary)
        {
            ArgumentNullException.ThrowIfNull(summary);
            TransactionId = summary.Handoff.TransactionId;
            CreatedAtText = summary.Handoff.CreatedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
            ProducerText = summary.Handoff.Producer.ApplicationId;
            IntegrationApplicationIdentity target = summary.Handoff.Context.ConsumerBuild;
            string shortCommit = target.SourceCommit.Length > 8
                ? target.SourceCommit.Substring(0, 8)
                : target.SourceCommit;
            TargetText = $"{target.ApplicationId} {target.ApplicationVersion} @{shortCommit} / {target.SourceState}";
            HasAcknowledgement = summary.HasAcknowledgement;
            HasResult = summary.HasResult;
            IsTwoDTarget = summary.Handoff.Context.Modality == IntegrationInspectionModality.TwoD
                && summary.Handoff.Context.InputKind == IntegrationInspectionInputKind.Image
                && string.Equals(
                    summary.Handoff.Context.ConsumerBuild.ApplicationId,
                    IntegrationApplicationIds.TwoDStudio,
                    StringComparison.Ordinal);
        }

        public Guid TransactionId { get; }
        public string TransactionIdText => TransactionId.ToString("D");
        public string CreatedAtText { get; }
        public string ProducerText { get; }
        public string TargetText { get; }
        public bool HasAcknowledgement { get; }
        public bool HasResult { get; }
        public bool IsTwoDTarget { get; }
        public string AcknowledgementText => OpenVisionLanguageService.T(HasAcknowledgement ? "MessageBox.Yes" : "MessageBox.No");
        public string ResultText => OpenVisionLanguageService.T(HasResult ? "MessageBox.Yes" : "MessageBox.No");

        public event PropertyChangedEventHandler PropertyChanged;

        internal void RefreshLocalization()
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(AcknowledgementText)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ResultText)));
        }
    }

    internal sealed class OpenVisionTcpIntegrationSettings
    {
        public const int CurrentSchemaVersion = 1;

        public int SchemaVersion { get; set; } = CurrentSchemaVersion;
        public string LocalExchangeRoot { get; set; } = string.Empty;
        public string ListenAddress { get; set; } = "127.0.0.1";
        public int ListenPort { get; set; } = 45102;
        public string PeerHost { get; set; } = "127.0.0.1";
        public int PeerPort { get; set; } = 45103;

        public static OpenVisionTcpIntegrationSettings CreateDefault() => new OpenVisionTcpIntegrationSettings
        {
            LocalExchangeRoot = Path.Combine(AppPathService.DataRootDirectory, "INTEGRATION", "2D")
        };
    }

    internal static class OpenVisionTcpIntegrationSettingsStore
    {
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true
        };

        internal static string SettingsPath => Path.Combine(
            AppPathService.DataRootDirectory,
            "CONFIG",
            "UI",
            "TcpIntegration2D.json");

        public static OpenVisionTcpIntegrationSettings Load(out string warning)
        {
            warning = string.Empty;
            if (!File.Exists(SettingsPath))
            {
                return OpenVisionTcpIntegrationSettings.CreateDefault();
            }

            try
            {
                OpenVisionTcpIntegrationSettings settings = JsonSerializer.Deserialize<OpenVisionTcpIntegrationSettings>(
                    File.ReadAllText(SettingsPath),
                    JsonOptions);
                if (settings == null
                    || settings.SchemaVersion != OpenVisionTcpIntegrationSettings.CurrentSchemaVersion)
                {
                    warning = "Saved TCP settings are missing or incompatible; defaults were restored without starting listening.";
                    return OpenVisionTcpIntegrationSettings.CreateDefault();
                }

                return settings;
            }
            catch (Exception exception)
            {
                warning = "Saved TCP settings could not be read; defaults were restored without starting listening. "
                    + exception.GetBaseException().Message;
                return OpenVisionTcpIntegrationSettings.CreateDefault();
            }
        }

        public static void Save(OpenVisionTcpIntegrationSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
            string directory = Path.GetDirectoryName(SettingsPath);
            Directory.CreateDirectory(directory);
            string temporaryPath = Path.Combine(
                directory,
                ".TcpIntegration2D." + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                File.WriteAllText(temporaryPath, JsonSerializer.Serialize(settings, JsonOptions));
                File.Move(temporaryPath, SettingsPath, overwrite: true);
            }
            finally
            {
                if (File.Exists(temporaryPath))
                {
                    File.Delete(temporaryPath);
                }
            }
        }
    }
}
