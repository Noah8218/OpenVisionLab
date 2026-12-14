using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace OpenVisionLab
{
    internal sealed class OpenVisionShellHostDirectRunPresenter
    {
        private readonly FrameworkElement resourceHost;
        private readonly Border panel;
        private readonly Border badge;
        private readonly TextBlock badgeText;
        private readonly TextBlock titleText;
        private readonly TextBlock routeText;
        private readonly TextBlock statusText;
        private readonly Func<string> selectedTitleProvider;
        private DirectRunDisplayState displayState = DirectRunDisplayState.WorkspaceEmpty;
        private string lastTackTime = string.Empty;

        public OpenVisionShellHostDirectRunPresenter(
            FrameworkElement resourceHost,
            Border panel,
            Border badge,
            TextBlock badgeText,
            TextBlock titleText,
            TextBlock routeText,
            TextBlock statusText,
            Func<string> selectedTitleProvider)
        {
            this.resourceHost = resourceHost;
            this.panel = panel;
            this.badge = badge;
            this.badgeText = badgeText;
            this.titleText = titleText;
            this.routeText = routeText;
            this.statusText = statusText;
            this.selectedTitleProvider = selectedTitleProvider;
        }

        public bool UsesToolRouteText => displayState == DirectRunDisplayState.Pending || displayState == DirectRunDisplayState.Succeeded;

        public void SetWorkspaceEmpty()
        {
            displayState = DirectRunDisplayState.WorkspaceEmpty;
            SetBadgeText(OpenVisionLanguageService.T("Shell.WorkspaceStatus.EmptyBadge"));
            SetBadgeBrush("OpenVision.Workbench.StaleBrush", Brushes.DarkGoldenrod);
            SetTitleText(OpenVisionLanguageService.T("Shell.WorkspaceStatus.EmptyTitle"));
            SetRouteText(OpenVisionLanguageService.T("Shell.WorkspaceStatus.EmptyRoute"));
            SetStatusText(OpenVisionLanguageService.T("Shell.WorkspaceStatus.EmptyStatus"));
            SetStatusBrush("OpenVision.Workbench.AccentBrush", Brushes.LightBlue);
        }

        public void SetImageReady()
        {
            displayState = DirectRunDisplayState.ImageReady;
            SetBadgeText(OpenVisionLanguageService.T("Shell.MainAction.ReadyBadge"));
            SetBadgeBrush("OpenVision.Workbench.StaleBrush", Brushes.DarkGoldenrod);
            SetTitleText(OpenVisionLanguageService.T("Shell.MainAction.ImageReadyTitle"));
            SetRouteText(OpenVisionLanguageService.T("Shell.MainAction.ImageReadyRoute"));
            SetStatusText(OpenVisionLanguageService.T("Shell.MainAction.ImageReadyStatus"));
            SetStatusBrush("OpenVision.Workbench.AccentBrush", Brushes.LightBlue);
        }

        public void SetSampleReady()
        {
            displayState = DirectRunDisplayState.SampleReady;
            SetBadgeText(OpenVisionLanguageService.T("Shell.MainAction.ReadyBadge"));
            SetBadgeBrush("OpenVision.Workbench.OkBrush", Brushes.SeaGreen);
            SetTitleText(OpenVisionLanguageService.T("Shell.WorkspaceStatus.SampleTitle"));
            SetRouteText(OpenVisionLanguageService.T("Shell.WorkspaceStatus.SampleRoute"));
            SetStatusText(OpenVisionLanguageService.T("Shell.WorkspaceStatus.SampleStatus"));
            SetStatusBrush("OpenVision.Workbench.OkBrush", Brushes.SeaGreen);
        }

        public void SetPending()
        {
            displayState = DirectRunDisplayState.Pending;
            SetBadgeText(OpenVisionLanguageService.T("Shell.DirectBadgeReady"));
            SetBadgeBrush("OpenVision.Workbench.StaleBrush", Brushes.DarkGoldenrod);
            SetTitleText(selectedTitleProvider?.Invoke());
            SetStatusText(OpenVisionLanguageService.T("Shell.DirectStatusReadyDetail"));
            SetStatusBrush("OpenVision.Workbench.AccentBrush", Brushes.LightBlue);
        }

        public void SetSucceeded(string tackTime)
        {
            displayState = DirectRunDisplayState.Succeeded;
            lastTackTime = tackTime ?? string.Empty;
            SetBadgeText(OpenVisionLanguageService.T("Shell.DirectBadgeOk"));
            SetBadgeBrush("OpenVision.Workbench.OkBrush", Brushes.SeaGreen);
            string elapsed = string.IsNullOrWhiteSpace(tackTime)
                ? OpenVisionLanguageService.T("Shell.DirectStatusOk")
                : string.Format(CultureInfo.CurrentCulture, OpenVisionLanguageService.T("Shell.DirectStatusOkFormat"), tackTime);
            SetTitleText(selectedTitleProvider?.Invoke());
            SetStatusText(elapsed);
            SetStatusBrush("OpenVision.Workbench.OkBrush", Brushes.SeaGreen);
        }

        public void SetRouteText(string text)
        {
            if (routeText != null)
            {
                routeText.Text = text ?? string.Empty;
            }
        }

        public void ApplyLocalization()
        {
            switch (displayState)
            {
                case DirectRunDisplayState.ImageReady:
                    SetImageReady();
                    break;
                case DirectRunDisplayState.SampleReady:
                    SetSampleReady();
                    break;
                case DirectRunDisplayState.Pending:
                    SetPending();
                    break;
                case DirectRunDisplayState.Succeeded:
                    SetSucceeded(lastTackTime);
                    break;
                default:
                    SetWorkspaceEmpty();
                    break;
            }
        }

        private void SetTitleText(string text)
        {
            if (titleText != null)
            {
                titleText.Text = text ?? string.Empty;
            }
        }

        private void SetBadgeText(string text)
        {
            if (badgeText != null)
            {
                badgeText.Text = text ?? string.Empty;
            }
        }

        private void SetStatusText(string text)
        {
            if (statusText != null)
            {
                statusText.Text = text ?? string.Empty;
            }
        }

        private void SetStatusBrush(string resourceKey, Brush fallback)
        {
            SetBrush(statusText, TextBlock.ForegroundProperty, resourceKey, fallback);
        }

        private void SetBadgeBrush(string resourceKey, Brush fallback)
        {
            SetBrush(badge, Border.BackgroundProperty, "OpenVision.Workbench.PanelAltBrush", Brushes.Transparent);
            SetBrush(badgeText, TextBlock.ForegroundProperty, resourceKey, fallback);
            SetBrush(panel, Border.BorderBrushProperty, resourceKey, fallback);
        }

        private void SetBrush(FrameworkElement element, DependencyProperty property, string resourceKey, Brush fallback)
        {
            if (element == null) { return; }
            if (resourceHost?.TryFindResource(resourceKey) is Brush) { element.SetResourceReference(property, resourceKey); }
            else { element.SetValue(property, fallback); }
        }


        private enum DirectRunDisplayState
        {
            WorkspaceEmpty,
            ImageReady,
            SampleReady,
            Pending,
            Succeeded
        }
    }
}
