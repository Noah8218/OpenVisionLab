using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

namespace OpenVisionLab
{
    internal sealed class OpenVisionRecipeExecutionSessionViewModel : INotifyPropertyChanged, INotifyPropertyChanging
    {
        private bool isValidationSuiteRunning;
        private bool isLocalValidationSetRunning;
        private bool isSampleCheckRunning;
        private bool isPairCheckRunning;
        private bool isCatalogBenchmarkRunning;
        private bool stopRequested;
        private string statusText = string.Empty;
        private string executionStatusText = string.Empty;
        private bool hasCatalogBenchmarkSamples;
        private OpenVisionRecipeSampleRunSummary latestSampleRunSummary = OpenVisionRecipeSampleRunSummary.Empty;
        private OpenVisionRecipePairRunSummary latestPairRunSummary = OpenVisionRecipePairRunSummary.Empty;
        private OpenVisionRecipeCatalogBenchmarkSummary latestCatalogBenchmarkSummary = OpenVisionRecipeCatalogBenchmarkSummary.Empty;
        private readonly OpenVisionRecipeValidationSetRunner validationSetRunner = new OpenVisionRecipeValidationSetRunner();
        private readonly OpenVisionRecipeSelectedSampleExecutionOwner selectedSampleExecutionOwner =
            new OpenVisionRecipeSelectedSampleExecutionOwner();
        private readonly OpenVisionRecipePairExecutionOwner pairExecutionOwner =
            new OpenVisionRecipePairExecutionOwner();
        private readonly OpenVisionRecipeCatalogExecutionOwner catalogExecutionOwner =
            new OpenVisionRecipeCatalogExecutionOwner();

        public event PropertyChangedEventHandler PropertyChanged;

        public event PropertyChangingEventHandler PropertyChanging;

        public event EventHandler BatchRunSaved;

        // Requery commands at the existing workflow boundaries, after status and summary updates.
        public event EventHandler CommandStateChanged;

        public bool IsValidationSuiteRunning
        {
            get => isValidationSuiteRunning;
            private set => SetField(ref isValidationSuiteRunning, value);
        }

        public bool IsLocalValidationSetRunning
        {
            get => isLocalValidationSetRunning;
            private set => SetField(ref isLocalValidationSetRunning, value);
        }

        public bool IsSampleCheckRunning
        {
            get => isSampleCheckRunning;
            private set => SetField(ref isSampleCheckRunning, value);
        }

        public bool IsPairCheckRunning
        {
            get => isPairCheckRunning;
            private set => SetField(ref isPairCheckRunning, value);
        }

        public bool IsCatalogBenchmarkRunning
        {
            get => isCatalogBenchmarkRunning;
            private set => SetField(ref isCatalogBenchmarkRunning, value);
        }

        public bool StopRequested
        {
            get => stopRequested;
            private set => SetField(ref stopRequested, value);
        }

        public string StatusText
        {
            get => statusText;
            private set => SetField(ref statusText, value ?? string.Empty);
        }

        public string ExecutionStatusText
        {
            get => executionStatusText;
            private set
            {
                executionStatusText = value ?? string.Empty;
                // The shell status may have changed independently since the previous execution update.
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ExecutionStatusText)));
            }
        }

        public OpenVisionRecipeSampleRunSummary LatestSampleRunSummary
        {
            get => latestSampleRunSummary;
            set => SetField(ref latestSampleRunSummary, value ?? OpenVisionRecipeSampleRunSummary.Empty);
        }

        public OpenVisionRecipePairRunSummary LatestPairRunSummary
        {
            get => latestPairRunSummary;
            set => SetField(ref latestPairRunSummary, value ?? OpenVisionRecipePairRunSummary.Empty);
        }

        public OpenVisionRecipeCatalogBenchmarkSummary LatestCatalogBenchmarkSummary
        {
            get => latestCatalogBenchmarkSummary;
            set => SetField(ref latestCatalogBenchmarkSummary, value ?? OpenVisionRecipeCatalogBenchmarkSummary.Empty);
        }

        public bool HasCatalogBenchmarkSamples
        {
            get => hasCatalogBenchmarkSamples;
            set => SetField(ref hasCatalogBenchmarkSamples, value);
        }

        public bool CanStop => IsLocalValidationSetRunning && !StopRequested;

        public async Task RunLocalValidationSetAsync(string recipeName, string pipelineName, OpenVisionRecipeValidationSetOption option)
        {
            string setName = option.Name;
            OpenVisionRecipeValidationSetRunRequest runRequest = validationSetRunner.CreateRunRequest(
                recipeName,
                pipelineName,
                option,
                () => StopRequested,
                (completed, total) =>
                {
                    StatusText = string.Format(
                        CultureInfo.CurrentCulture,
                        OpenVisionLanguageService.T("Recipe.ExecutionSession.RunLocalValidationSetAsync.RunningLocalSet"),
                        setName,
                        completed,
                        total);
                });

            StartValidationSuite(
                true,
                (OpenVisionLanguageService.T("Recipe.ExecutionSession.RunLocalValidationSetAsync.RunningLocalSet2") + " ") + runRequest.SetName);
            ExecutionStatusText = StatusText;
            CommandStateChanged?.Invoke(this, EventArgs.Empty);

            try
            {
                OpenVisionRecipeValidationSetRunResult runResult =
                    await validationSetRunner.RunAsync(runRequest);
                BatchRunSaved?.Invoke(this, EventArgs.Empty);
                StatusText = string.Format(
                    CultureInfo.CurrentCulture,
                    runResult.IsPartial
                        ? OpenVisionLanguageService.T("Recipe.ExecutionSession.RunLocalValidationSetAsync.ImageListRunStoppedAnd")
                        : OpenVisionLanguageService.T("Recipe.ExecutionSession.RunLocalValidationSetAsync.ImageListRunSavedJudgments"),
                    runResult.CorrectCount,
                    runResult.CompletedCount,
                    runResult.SummaryPath);
                ExecutionStatusText = StatusText;
            }
            catch (Exception ex)
            {
                StatusText = (OpenVisionLanguageService.T("Recipe.ExecutionSession.RunLocalValidationSetAsync.LocalSetERROR") + " ") + ex.GetBaseException().Message;
                ExecutionStatusText = StatusText;
            }
            finally
            {
                CompleteValidationSuite();
                CommandStateChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public async Task RunValidationSuiteAsync(
            string scope,
            string recipeName,
            string pipelineName,
            OpenVisionRecipeSampleOption sampleOption,
            OpenVisionRecipeValidationSetOption validationSetOption)
        {
            if (string.Equals(
                    scope,
                    OpenVisionRecipeValidationSuiteScopeOption.LocalValidationSetKey,
                    StringComparison.OrdinalIgnoreCase))
            {
                if (validationSetOption?.Set == null)
                {
                    return;
                }

                await RunLocalValidationSetAsync(recipeName, pipelineName, validationSetOption);
                return;
            }

            if (string.Equals(
                    scope,
                    OpenVisionRecipeValidationSuiteScopeOption.GoodBadPairKey,
                    StringComparison.OrdinalIgnoreCase))
            {
                StatusText = OpenVisionLanguageService.T("Recipe.ExecutionSession.RunValidationSuiteAsync.StartedGoodBadSuite");
                await RunSelectedSamplePairCheckAsync(recipeName, pipelineName, sampleOption);
                return;
            }

            if (string.Equals(
                    scope,
                    OpenVisionRecipeValidationSuiteScopeOption.CatalogKey,
                    StringComparison.OrdinalIgnoreCase))
            {
                StatusText = OpenVisionLanguageService.T("Recipe.ExecutionSession.RunValidationSuiteAsync.StartedCatalogSuite");
                await RunCatalogBenchmarkAsync(recipeName, pipelineName);
                return;
            }

            await RunSelectedSampleValidationSuiteAsync(recipeName, pipelineName, sampleOption);
        }

        public async Task RunSelectedSampleValidationSuiteAsync(string recipeName, string pipelineName, OpenVisionRecipeSampleOption sampleOption)
        {
            StartValidationSuite(
                false,
                (OpenVisionLanguageService.T("Recipe.ExecutionSession.RunSelectedSampleValidationSuiteAsync.RunningSelectedSampleSuite") + " ") + sampleOption.SampleName);
            StartSampleCheck();
            LatestSampleRunSummary = OpenVisionRecipeSampleRunSummary.CreateRunning(sampleOption, recipeName, pipelineName);
            ExecutionStatusText = StatusText;
            CommandStateChanged?.Invoke(this, EventArgs.Empty);

            DateTime startedAt = DateTime.Now;
            try
            {
                (VisionPipelineSampleCheckResult result, string summaryPath) =
                    await selectedSampleExecutionOwner.RunSuiteAsync(
                        recipeName,
                        pipelineName,
                        sampleOption,
                        startedAt);
                LatestSampleRunSummary = OpenVisionRecipeSampleRunSummary.FromResult(sampleOption, recipeName, pipelineName, result);
                BatchRunSaved?.Invoke(this, EventArgs.Empty);
                StatusText = (OpenVisionLanguageService.T("Recipe.ExecutionSession.RunSelectedSampleValidationSuiteAsync.SelectedSampleSuiteSaved") + " ") + summaryPath;
                ExecutionStatusText = (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FromResult.SampleCheck") + " ") + result.Status + ": " + sampleOption.SampleName;
            }
            catch (Exception ex)
            {
                VisionPipelineSampleCheckResult result = VisionPipelineSampleCheckService.CreateErrorResult(
                    ex.GetBaseException().Message);
                LatestSampleRunSummary = OpenVisionRecipeSampleRunSummary.FromResult(sampleOption, recipeName, pipelineName, result);
                StatusText = (OpenVisionLanguageService.T("Recipe.ExecutionSession.RunSelectedSampleValidationSuiteAsync.SelectedSampleSuiteERROR") + " ") + result.Message;
                ExecutionStatusText = StatusText;
            }
            finally
            {
                CompleteSampleCheck();
                CompleteValidationSuite();
                CommandStateChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public async Task RunSelectedSampleCheckAsync(string recipeName, string pipelineName, OpenVisionRecipeSampleOption sampleOption)
        {
            StartSampleCheck();
            LatestSampleRunSummary = OpenVisionRecipeSampleRunSummary.CreateRunning(sampleOption, recipeName, pipelineName);
            ExecutionStatusText = (OpenVisionLanguageService.T("Recipe.ExecutionSession.RunSelectedSampleCheckAsync.RunningSampleCheck") + " ") + sampleOption.SampleName;
            CommandStateChanged?.Invoke(this, EventArgs.Empty);

            try
            {
                VisionPipelineSampleCheckResult result =
                    await selectedSampleExecutionOwner.RunCheckAsync(recipeName, pipelineName, sampleOption);
                LatestSampleRunSummary = OpenVisionRecipeSampleRunSummary.FromResult(sampleOption, recipeName, pipelineName, result);
                ExecutionStatusText = (OpenVisionLanguageService.T("Recipe.SampleRunSummary.FromResult.SampleCheck") + " ") + result.Status + ": " + sampleOption.SampleName;
            }
            catch (Exception ex)
            {
                VisionPipelineSampleCheckResult result = VisionPipelineSampleCheckService.CreateErrorResult(
                    ex.GetBaseException().Message);
                LatestSampleRunSummary = OpenVisionRecipeSampleRunSummary.FromResult(sampleOption, recipeName, pipelineName, result);
                ExecutionStatusText = (OpenVisionLanguageService.T("Recipe.ExecutionSession.RunSelectedSampleCheckAsync.SampleCheckERROR") + " ") + result.Message;
            }
            finally
            {
                CompleteSampleCheck();
                CommandStateChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public async Task RunSelectedSamplePairCheckAsync(string recipeName, string pipelineName, OpenVisionRecipeSampleOption sampleOption)
        {
            IReadOnlyList<VisionPipelineSampleCatalogItem> pairSamples = pairExecutionOwner.GetPairSamples(sampleOption.Sample);

            StartPairCheck();
            LatestPairRunSummary = OpenVisionRecipePairRunSummary.CreateRunning(sampleOption, pipelineName, pairSamples.Count);
            ExecutionStatusText = (OpenVisionLanguageService.T("Recipe.ExecutionSession.RunSelectedSamplePairCheckAsync.RunningGoodBadPairCheck") + " ") + sampleOption.Sample.PairGroup;
            CommandStateChanged?.Invoke(this, EventArgs.Empty);

            DateTime startedAt = DateTime.Now;
            try
            {
                (IReadOnlyList<OpenVisionRecipePairSampleRunSummary> pairResults, string summaryPath) =
                    await pairExecutionOwner.RunAsync(
                        recipeName,
                        pipelineName,
                        sampleOption,
                        pairSamples,
                        startedAt);
                LatestPairRunSummary = OpenVisionRecipePairRunSummary.FromResults(
                    sampleOption,
                    pipelineName,
                    pairResults,
                    summaryPath);
                BatchRunSaved?.Invoke(this, EventArgs.Empty);
                StatusText = (OpenVisionLanguageService.T("Recipe.ExecutionSession.RunSelectedSamplePairCheckAsync.GoodBadSuiteSaved") + " ") + summaryPath;
                ExecutionStatusText = LatestPairRunSummary.StatusText + ": " + sampleOption.Sample.PairGroup;
            }
            catch (Exception ex)
            {
                LatestPairRunSummary = OpenVisionRecipePairRunSummary.FromError(
                    sampleOption,
                    pipelineName,
                    ex.GetBaseException().Message);
                StatusText = (OpenVisionLanguageService.T("Recipe.ExecutionSession.RunSelectedSamplePairCheckAsync.GoodBadSuiteERROR") + " ") + ex.GetBaseException().Message;
                ExecutionStatusText = (OpenVisionLanguageService.T("Recipe.ExecutionSession.RunSelectedSamplePairCheckAsync.PairCheckERROR") + " ") + ex.GetBaseException().Message;
            }
            finally
            {
                CompletePairCheck();
                CommandStateChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public async Task RunCatalogBenchmarkAsync(string recipeName, string pipelineName)
        {
            IReadOnlyList<VisionPipelineSampleCatalogItem> samples = catalogExecutionOwner.GetBenchmarkSamples();
            if (samples.Count == 0)
            {
                HasCatalogBenchmarkSamples = false;
                CommandStateChanged?.Invoke(this, EventArgs.Empty);
                return;
            }

            StartCatalogBenchmark();
            LatestCatalogBenchmarkSummary = OpenVisionRecipeCatalogBenchmarkSummary.CreateRunning(pipelineName, samples.Count);
            ExecutionStatusText = (OpenVisionLanguageService.T("Recipe.ExecutionSession.RunCatalogBenchmarkAsync.RunningCatalogBenchmark") + " ") + pipelineName;
            CommandStateChanged?.Invoke(this, EventArgs.Empty);

            DateTime startedAt = DateTime.Now;
            try
            {
                (IReadOnlyList<VisionPipelineBatchSampleRunResult> storageResults, string summaryPath) =
                    await catalogExecutionOwner.RunAsync(
                        recipeName,
                        pipelineName,
                        samples,
                        startedAt,
                        (completed, total, results) =>
                        {
                            LatestCatalogBenchmarkSummary = OpenVisionRecipeCatalogBenchmarkSummary.CreateProgress(
                                pipelineName,
                                completed,
                                total,
                                results);
                        });
                LatestCatalogBenchmarkSummary = OpenVisionRecipeCatalogBenchmarkSummary.FromResults(
                    pipelineName,
                    storageResults,
                    summaryPath);
                BatchRunSaved?.Invoke(this, EventArgs.Empty);
                StatusText = (OpenVisionLanguageService.T("Recipe.ExecutionSession.RunCatalogBenchmarkAsync.CatalogSuiteSaved") + " ") + summaryPath;
                ExecutionStatusText = LatestCatalogBenchmarkSummary.CompactText;
            }
            catch (Exception ex)
            {
                LatestCatalogBenchmarkSummary = OpenVisionRecipeCatalogBenchmarkSummary.FromError(
                    pipelineName,
                    ex.GetBaseException().Message);
                StatusText = (OpenVisionLanguageService.T("Recipe.ExecutionSession.RunCatalogBenchmarkAsync.CatalogSuiteERROR") + " ") + ex.GetBaseException().Message;
                ExecutionStatusText = (OpenVisionLanguageService.T("Recipe.ExecutionSession.RunCatalogBenchmarkAsync.CatalogBenchmarkERROR") + " ") + ex.GetBaseException().Message;
            }
            finally
            {
                CompleteCatalogBenchmark();
                CommandStateChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        private void StartValidationSuite(bool isLocalValidationSet, string status)
        {
            IsValidationSuiteRunning = true;
            IsLocalValidationSetRunning = isLocalValidationSet;
            StopRequested = false;
            StatusText = status;
        }

        public bool RequestStop(string status)
        {
            if (!CanStop)
            {
                return false;
            }

            StopRequested = true;
            StatusText = status;
            ExecutionStatusText = StatusText;
            CommandStateChanged?.Invoke(this, EventArgs.Empty);
            return true;
        }

        private void CompleteValidationSuite()
        {
            IsValidationSuiteRunning = false;
            IsLocalValidationSetRunning = false;
            StopRequested = false;
        }

        private void StartSampleCheck()
        {
            IsSampleCheckRunning = true;
        }

        private void CompleteSampleCheck()
        {
            IsSampleCheckRunning = false;
        }

        private void StartPairCheck()
        {
            IsPairCheckRunning = true;
        }

        private void CompletePairCheck()
        {
            IsPairCheckRunning = false;
        }

        private void StartCatalogBenchmark()
        {
            IsCatalogBenchmarkRunning = true;
        }

        private void CompleteCatalogBenchmark()
        {
            IsCatalogBenchmarkRunning = false;
        }

        public void SetStatus(string value)
        {
            StatusText = value;
        }

        private bool SetField<T>(
            ref T field,
            T value,
            [CallerMemberName] string propertyName = null)
        {
            if (Equals(field, value))
            {
                return false;
            }

            PropertyChanging?.Invoke(this, new PropertyChangingEventArgs(propertyName));
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
            return true;
        }
    }
}
