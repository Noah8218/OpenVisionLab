using OpenVisionLab.Logging;
using OpenVisionLab.Logging.Model;
using OpenVisionLab.Vision2D.Pipeline;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OpenVisionLab
{
    /// <summary>
    /// 이미지 목록의 일괄 검사(F6)가 끝났을 때 이번 실행에서 처리한 이미지의 결과를 레시피 실행 이력에 한 건으로 남깁니다.
    /// 이력에 남는 것은 실행 결과(OK/NG/오류, 시간, 판정 지표)입니다. 양품/불량 라벨이 있어도 정답 대조(오검·미검)는
    /// 기록하지 않습니다. 정답 대조는 검증 세트 실행이 맡습니다.
    /// </summary>
    internal static class OpenVisionMainBatchHistoryRecorder
    {
        internal const string SuiteName = "Main batch";
        internal const string SuiteKindCompleted = "MainBatch";
        internal const string SuiteKindStopped = "MainBatchPartial";

        /// <summary>
        /// 저장된 레시피·파이프라인이 있을 때만 기록합니다(저장하지 않은 레시피는 이력 폴더를 새로 만들지 않습니다).
        /// 이력 저장 실패는 일괄 검사 결과에 영향을 주지 않도록 로그만 남기고 빈 문자열을 돌려줍니다.
        /// </summary>
        internal static string TryRecord(string recipeName, string pipelineName, DateTime startedAt, DateTime finishedAt,
            IReadOnlyList<OpenVisionWorkbenchImageItem> processed, bool stopped)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(recipeName) || string.IsNullOrWhiteSpace(pipelineName) || processed == null) { return string.Empty; }
                OpenVisionWorkbenchImageItem[] items = processed.Where(item => item?.Result != null && item.Result.Source == "batch").ToArray();
                if (items.Length == 0) { return string.Empty; }
                if (!File.Exists(RecipeWorkspaceService.GetVisionPipelinePath(recipeName, pipelineName))) { return string.Empty; }

                List<VisionPipelineBatchSampleRunResult> rows = items.Select(CreateRow).ToList();
                VisionPipeline snapshot = items.Select(item => item.Result.Definition).FirstOrDefault(definition => definition != null);
                string notes = "Source=MainImageList; Execution=Sequential; Labels=NotUsed; State=" + (stopped ? "StoppedPartial" : "Completed");
                return VisionPipelineBatchRunSummaryStorage.Save(
                    recipeName,
                    pipelineName,
                    startedAt,
                    finishedAt,
                    rows,
                    suiteName: SuiteName,
                    suiteKind: stopped ? SuiteKindStopped : SuiteKindCompleted,
                    notes: notes,
                    pipelineSnapshot: snapshot);
            }
            catch (Exception exception)
            {
                OVLog.Write(LogCategory.Main, LogLevel.Error, "Main batch history was not recorded.", recipeName + "/" + pipelineName, exception);
                return string.Empty;
            }
        }

        private static VisionPipelineBatchSampleRunResult CreateRow(OpenVisionWorkbenchImageItem item)
        {
            OpenVisionWorkbenchImageResult result = item.Result;
            string verdict = result.Verdict ?? string.Empty;
            bool executionCompleted = !string.Equals(verdict, "Error", StringComparison.Ordinal);
            // Done(판정 조건 없음)·NoDetection(찾을 대상 없음)은 실행은 끝났지만 OK/NG를 정하지 않은 결과입니다.
            bool noGate = verdict == "Done" || verdict == "NoDetection";
            bool success = verdict == "Ok" || noGate;
            string status = verdict == "Ok" ? "OK" : verdict == "Ng" ? "NG" : verdict == "Error" ? "ERROR" : "RUN OK";
            VisionPipelineBatchSampleRunResult row = new VisionPipelineBatchSampleRunResult
            {
                SampleName = item.Name,
                Status = status,
                Success = success,
                TotalMilliseconds = double.IsFinite(result.ElapsedMilliseconds) ? result.ElapsedMilliseconds : 0D,
                FailedStep = result.FailedStep ?? string.Empty,
                Message = result.Error ?? string.Empty,
                ReportPath = item.Path,
                SampleImagePath = item.Path,
                PairGroup = "Main image list",
                PairRole = "UNLABELED",
                ExpectedText = noGate ? "Execution-only; no acceptance verdict" : "Acceptance gate result retained",
                MetricText = result.KeyValues ?? string.Empty,
                MetricReviewText = string.Empty,
                FinalLayer = result.Definition?.Steps?.LastOrDefault()?.OutputLayer ?? string.Empty,
                OverlayCount = string.Empty,
                ActionSummary = "Main batch image run.",
                RunReportPath = string.Empty
            };
            VisionPipelineBatchOutcomeContract.Apply(row, executionCompleted, success, hasJudgment: false, expectedSuccess: false, judgmentCorrect: false);
            return row;
        }
    }
}
