using OpenVisionLab.Common;
using OpenVisionLab.Core.Integration;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Windows.Media.Imaging;

namespace OpenVisionLab
{
    // Write the captured run, never run the recipe a second time to produce an illustration.
    internal static class VisionReplayReport
    {
        internal static string Write(string parent, IReadOnlyList<VisionReplayRow> rows, CancellationToken token)
        {
            if (rows.Count == 0) { throw VisionReplaySet.Invalid(); }
            VisionPipelineReplayFolder.CheckLocal(Path.GetFullPath(parent));
            string target = Path.Combine(Path.GetFullPath(parent), "Report-" + Guid.NewGuid().ToString("N"));
            string folder = target + ".partial";
            Directory.CreateDirectory(folder);
            VisionPipelineReplayFolder.CheckLocal(folder);
            using (var html = new StreamWriter(Path.Combine(folder, "index.html"), false, new UTF8Encoding(false)))
            using (var csv = new StreamWriter(Path.Combine(folder, "results.csv"), false, new UTF8Encoding(true)))
            {
                html.WriteLine("<!doctype html><meta charset=utf-8><meta name=viewport content='width=device-width, initial-scale=1'>");
                html.WriteLine("<style>body{font:15px/1.55 system-ui;margin:3% auto;padding:0 3%;max-width:1050px;color:#172333;background:#fff;overflow-wrap:anywhere}img{max-height:320px;max-width:100%}figure{margin:0;flex:1;min-width:210px}section{display:flex;flex-wrap:wrap;gap:1rem}table{border-collapse:collapse;width:100%;margin:1em 0;font-variant-numeric:tabular-nums}td,th{text-align:left;border-bottom:1px solid #ccd4df;padding:.42rem}th{background:#edf2f6}small{color:#53647d}article{break-before:page;border-top:1px solid #ccd4df;margin:2rem 0}article:first-of-type{break-before:auto}@media(max-width:600px){th,td{font-size:12px;padding:3px}}</style>");
                html.WriteLine($"<title>{T("ReportTitle")}</title><h1>{T("ReportTitle")}</h1><a href='results.csv'>CSV</a>");
                csv.WriteLine("Image,SourceSHA256,Run,Result,Step,Name,Status,Metric,Value,Unit,Reason,ElapsedMs,Output");
                for (int i = 0; i < rows.Count; i++)
                {
                    token.ThrowIfCancellationRequested();
                    VisionReplayRow row = rows[i];
                    string id = (i + 1).ToString("D4", CultureInfo.InvariantCulture);
                    string image = id + Path.GetExtension(row.Source.Path).ToLowerInvariant();
                    VisionPipelineReplay.RequireImage(row.Source.Path);
                    using (var source = row.Source.Open())
                    using (var copy = File.Open(Path.Combine(folder, image), FileMode.CreateNew, FileAccess.Write))
                        source.CopyTo(copy);
                    html.WriteLine($"<article><h2>{id} · {H(row.Image)}</h2><small>SHA-256 {H(row.Source.Sha256)}</small><section>");
                    html.WriteLine($"<figure><figcaption>{T("Image")}</figcaption><a href='{image}'><img src='{image}' alt='{T("Image")}'></a></figure>");
                    SavePreview(row.OutputA, "A", row.LabelA);
                    if (row.B != null) SavePreview(row.OutputB, "B", row.LabelB);
                    html.WriteLine("</section>");
                    WriteResult(row.A, "A", row.OutputA != null);
                    if (row.B != null) WriteResult(row.B, "B", row.OutputB != null);
                    html.WriteLine("</article>");

                    void SavePreview(BitmapSource bitmap, string side, string label)
                    {
                        html.WriteLine($"<figure><figcaption>{H(label ?? side)}</figcaption>");
                        if (bitmap == null) { html.WriteLine(T("NoImage")); }
                        else
                        {
                            string file = id + "-" + side + ".png";
                            var encoder = new PngBitmapEncoder();
                            encoder.Frames.Add(BitmapFrame.Create(bitmap));
                            using var output = File.Open(Path.Combine(folder, file), FileMode.CreateNew, FileAccess.Write);
                            encoder.Save(output);
                            html.WriteLine($"<img src='{file}' alt='{H(label ?? side)}'>");
                        }
                        html.WriteLine("</figure>");
                    }

                    void WriteResult(VisionReplayResult result, string side, bool hasPreview)
                    {
                        html.WriteLine($"<h3>{side} · {H(VisionReplayRow.StatusText(result))} · {result.Milliseconds:0.###} ms</h3>");
                        html.WriteLine($"<small>{H(result.App)} · {H(result.Sdk)}</small>");
                        html.WriteLine($"<table><tr><th>{T("ReportStep")}</th><th>{T("ReportStatus")}</th><th>{T("Metric")}</th><th>{T("ReportValue")}</th><th>{T("ReportReason")}</th></tr>");
                        for (int j = 0; j < result.Steps.Length; j++)
                        {
                            VisionReplayStep step = result.Steps[j];
                            foreach (var metric in step.Metrics.DefaultIfEmpty())
                            {
                                string value = metric.Key == null ? "" : metric.Value.ToString("R", CultureInfo.InvariantCulture);
                                string unit = metric.Key == null ? "" : TwoDIntegrationMetricUnits.Resolve(metric.Key);
                                if (unit == TwoDIntegrationMetricUnits.Unknown) unit = "";
                                string name = $"{j + 1} · {step.Name}";
                                string preview = hasPreview ? id + "-" + side + ".png" : "";
                                html.WriteLine($"<tr><td>{H(name)}</td><td>{H(step.State)}</td><td>{H(metric.Key)}</td><td>{H(value.Length == 0 ? "—" : value + " " + unit)}</td><td>{H(step.Reason)}</td></tr>");
                                csv.WriteLine(string.Join(",", Csv(row.Image), row.Source.Sha256, side, Csv(result.Status), j + 1,
                                    Csv(step.Name), Csv(step.State), Csv(metric.Key), value, Csv(unit), Csv(step.Reason),
                                    step.Milliseconds?.ToString("R", CultureInfo.InvariantCulture), preview));
                            }
                        }
                        html.WriteLine("</table>");
                    }
                }
            }
            token.ThrowIfCancellationRequested();
            Directory.Move(folder, target);
            return target;
        }

        private static string H(string s) => WebUtility.HtmlEncode(s ?? "");
        private static string T(string key) => H(OpenVisionLanguageService.T("VisionTool.Replay." + key));

        private static string Csv(string s)
        {
            s ??= "";
            if (s.TrimStart() is [ '=' or '+' or '-' or '@', .. ]) s = "'" + s;
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }
    }
}