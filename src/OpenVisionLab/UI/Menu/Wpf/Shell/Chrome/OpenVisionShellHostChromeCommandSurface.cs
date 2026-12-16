using OpenVisionLab.Mvvm;
using System;
using System.Windows.Input;
using static OpenVisionLab.DEFINE;

namespace OpenVisionLab
{
    public sealed class OpenVisionShellHostChromeCommandSurface
    {
        private readonly Action toggleToolRail;
        private readonly OpenVisionShellHostCommandController commandController;
        private readonly OpenVisionShellHostLearnWindowController learnWindowController;
        private readonly OpenVisionShellHostToolWindowLifecycleController toolWindowLifecycleController;
        private readonly OpenVisionShellHostToolWindowController toolWindowController;
        private readonly Action<VISION_MENU> openGuidedSetupForTool;
        private readonly Action openTcpIntegration;

        internal OpenVisionShellHostChromeCommandSurface(
            Action toggleToolRail,
            OpenVisionShellHostCommandController commandController,
            OpenVisionShellHostLearnWindowController learnWindowController,
            OpenVisionShellHostToolWindowLifecycleController toolWindowLifecycleController,
            OpenVisionShellHostToolWindowController toolWindowController,
            Action<VISION_MENU> openGuidedSetupForTool,
            Action openTcpIntegration)
        {
            this.toggleToolRail = toggleToolRail ?? throw new ArgumentNullException(nameof(toggleToolRail));
            this.commandController = commandController ?? throw new ArgumentNullException(nameof(commandController));
            this.learnWindowController = learnWindowController ?? throw new ArgumentNullException(nameof(learnWindowController));
            this.toolWindowLifecycleController = toolWindowLifecycleController ?? throw new ArgumentNullException(nameof(toolWindowLifecycleController));
            this.toolWindowController = toolWindowController ?? throw new ArgumentNullException(nameof(toolWindowController));
            this.openGuidedSetupForTool = openGuidedSetupForTool ?? throw new ArgumentNullException(nameof(openGuidedSetupForTool));
            this.openTcpIntegration = openTcpIntegration ?? throw new ArgumentNullException(nameof(openTcpIntegration));

            ToggleToolRailCommand = new RelayCommand(this.toggleToolRail);
            OpenLearnCommand = new RelayCommand(this.learnWindowController.OpenLearn);
            OpenToolLearnCommand = new RelayCommand<object>(parameter =>
            {
                if (parameter is OpenVisionShellNavItem item)
                {
                    this.learnWindowController.OpenLearnForTool(item.Menu);
                }
            }, HasLearnTopic);
            OpenToolSamplesCommand = new RelayCommand<object>(parameter =>
            {
                if (parameter is OpenVisionShellNavItem item)
                {
                    this.learnWindowController.OpenSamplesForTool(item.Menu);
                }
            }, HasLearnTopic);
            OpenToolGuidedSetupCommand = new RelayCommand<object>(parameter =>
            {
                if (parameter is OpenVisionShellNavItem item && item.HasGuidedSetup)
                {
                    this.openGuidedSetupForTool(item.Menu);
                }
            });
            OpenImageCompareCommand = new RelayCommand(this.commandController.OpenImageCompare);
            OpenTutorialCommand = new RelayCommand(this.commandController.OpenTutorial);
            OpenTcpIntegrationCommand = new RelayCommand(this.openTcpIntegration);
            FloatDockedToolCommand = new RelayCommand(FloatDockedTool);
            CloseDockedToolCommand = new RelayCommand(CloseDockedTool);
        }

        public ICommand ToggleToolRailCommand { get; }

        public ICommand OpenLearnCommand { get; }

        public ICommand OpenToolLearnCommand { get; }

        public ICommand OpenToolSamplesCommand { get; }

        public ICommand OpenToolGuidedSetupCommand { get; }

        public ICommand OpenImageCompareCommand { get; }

        public ICommand OpenTutorialCommand { get; }

        public ICommand OpenTcpIntegrationCommand { get; }

        public ICommand FloatDockedToolCommand { get; }

        public ICommand CloseDockedToolCommand { get; }

        public void RefreshCanExecute()
        {
            CommandManager.InvalidateRequerySuggested();
        }

        private static bool HasLearnTopic(object parameter) =>
            parameter is OpenVisionShellNavItem item && OpenVisionLearnTopicCatalog.TryResolveForTool(item.Menu, out _);

        private void FloatDockedTool()
        {
            toolWindowLifecycleController.FloatDockedTool(toolWindowController.ShowWpfToolWindow);
            RefreshCanExecute();
        }

        private void CloseDockedTool()
        {
            toolWindowLifecycleController.CloseActiveWpfToolWindowByUser();
            RefreshCanExecute();
        }
    }
}
