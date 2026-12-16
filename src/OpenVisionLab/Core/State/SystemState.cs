using OpenVisionLab.Core;
using System;
using System.ComponentModel;
using System.IO;
using System.Reflection;
using System.Xml.Serialization;
using OpenVisionLab.Logging;

namespace OpenVisionLab
{
    [XmlRoot("SYSTEM")]
    public class SystemState
    {
        #region Events
        public event EventHandler EventChangedAuthorization;
        public event EventHandler EventChangedMenu;
        #endregion

        #region Enums
        public enum RunMode { READY, AUTO, ALARM, SIMULATION };
        public enum MenuKind { MAIN, VISION, MOTION };
        #endregion

        #region Fields
        private const string XmlName = "SYSTEM";
        private bool m_IsInitialized = false;
        private string m_strLastRecipe = "Default";
        private string m_strLastWorkspaceImagePath = string.Empty;
        private string m_strNotice = "-";
        private RunMode m_eMode = RunMode.READY;
        private MenuKind m_SelectedMenu = MenuKind.MAIN;
        private DEFINE.AUTHORIZATION m_Authorization = DEFINE.AUTHORIZATION.OPERATOR;
        #endregion

        #region Properties
        [XmlIgnore]
        public RunMode Mode
        {
            get { return m_eMode; }
            set
            {
                m_eMode = value;
            }
        }

        [XmlIgnore]
        public MenuKind Menu
        {
            get { return m_SelectedMenu; }
            set
            {
                m_SelectedMenu = value;
                EventChangedMenu?.Invoke(this, EventArgs.Empty);
            }
        }

        public string LastRecipe
        {
            get => m_strLastRecipe;
            set
            {
                LastRecipeUpdateTime = DateTime.Now.ToString("yyyy.MM.dd HH:mm:ss");
                m_strLastRecipe = value;
            }
        }

        public string LastRecipeUpdateTime { get; set; }

        public string LastWorkspaceImagePath
        {
            get => m_strLastWorkspaceImagePath;
            set => m_strLastWorkspaceImagePath = value ?? string.Empty;
        }

        [Category("LogConfig")]
        [DisplayName("LogConfig")]
        public LogConfig LogConfig { get; set; } = new LogConfig();

        [XmlIgnore]
        public string Notice
        {
            get { return m_strNotice; }
            set
            {
                m_strNotice = value;
            }
        }

        [XmlIgnore]
        public DEFINE.AUTHORIZATION Authorization
        {
            get => m_Authorization;
            set
            {
                m_Authorization = value;
                EventChangedAuthorization?.Invoke(this, EventArgs.Empty);
            }
        }
        #endregion

        #region Initialization
        public SystemState()
        {
            Initialize();
        }

        public void Initialize()
        {
            if (m_IsInitialized)
            {
                return;
            }

            EnsureRuntimeDirectories();
            LoadConfig();
            m_IsInitialized = true;
        }

        public void ApplyLogConfig()
        {
            LogConfig = LogConfig?.Normalize() ?? new LogConfig().Normalize();
            Directory.CreateDirectory(LogConfig.LogDirectory);

            OVLog.ApplyFilePolicy(
                LogConfig.LogDirectory,
                LogConfig.MaxBackupFileCount,
                LogConfig.MaximumFileSizeMB);

            OVLog.ApplyRetentionPolicy(
                LogConfig.LogDirectory,
                LogConfig.RetentionDays);
        }

        private void EnsureRuntimeDirectories()
        {
            RecipeWorkspaceService.EnsureRoot();
            AppPathService.EnsureDirectory("CONFIG");
        }
        #endregion

        #region Config
        [XmlIgnore, Browsable(false)]
        public SystemStateConfig WorkbenchLayoutPreferences { get; private set; } = new SystemStateConfig();

        internal bool ShouldOfferStartGuide => WorkbenchLayoutPreferences.WorkbenchStartGuidePending;

        public bool SaveWorkbenchLayout(SystemStateConfig preferences)
        {
            SystemStateConfig layout = preferences?.Copy() ?? new SystemStateConfig();
            layout.WorkbenchStartGuidePending = ShouldOfferStartGuide;
            WorkbenchLayoutPreferences = layout;
            try { return SaveConfig(); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                OVLog.Write(LogCategory.System, LogLevel.Warning, nameof(SaveWorkbenchLayout) + ": " + ex.Message);
                return false;
            }
        }

        internal bool TryFinishStartGuide()
        {
            if (!ShouldOfferStartGuide)
            {
                return true;
            }

            try
            {
                string path = RecipeWorkspaceService.GetSystemConfigPath(XmlName);
                SystemStateConfig config = CreateConfig();
                config.WorkbenchStartGuidePending = false;
                if (!SerializeHelper.SaveXmlFile(path, config))
                {
                    return false;
                }

                WorkbenchLayoutPreferences.WorkbenchStartGuidePending = false;
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                OVLog.Write(LogCategory.System, LogLevel.Warning, nameof(TryFinishStartGuide) + ": " + ex.Message);
                return false;
            }
        }

        public bool LoadConfig()
        {
            string strPath = RecipeWorkspaceService.GetSystemConfigPath(XmlName);
            SystemStateConfig defaults = CreateConfig();
            defaults.WorkbenchStartGuidePending = !File.Exists(strPath)
                && (m_IsInitialized ? ShouldOfferStartGuide : AppPathService.IsNewWorkbenchProfile);
            SystemStateConfig loaded = SerializeHelper.LoadOrCreateXmlFile(strPath, defaults, out bool isLoaded);
            WorkbenchLayoutPreferences = loaded;
            LastRecipe = loaded.LastRecipe;
            LastRecipeUpdateTime = loaded.LastRecipeUpdateTime;
            LastWorkspaceImagePath = loaded.LastWorkspaceImagePath;
            LogConfig = loaded.LogConfig?.Normalize() ?? new LogConfig().Normalize();
            return isLoaded;
        }

        public bool SaveConfig()
        {
            string strPath = RecipeWorkspaceService.GetSystemConfigPath(XmlName);
            return SerializeHelper.SaveXmlFile(strPath, CreateConfig());
        }

        private SystemStateConfig CreateConfig()
        {
            SystemStateConfig config = WorkbenchLayoutPreferences.Copy();
            config.LastRecipe = LastRecipe;
            config.LastRecipeUpdateTime = LastRecipeUpdateTime;
            config.LastWorkspaceImagePath = LastWorkspaceImagePath;
            config.LogConfig = LogConfig?.Normalize() ?? new LogConfig().Normalize();
            return config;
        }
        #endregion
    }

    [TypeConverter(typeof(ExpandableObjectConverter))]
    public class LogConfig
    {
        #region Constants
        private const int DefaultMaximumFileSizeMB = 100;
        private const int DefaultMaxBackupFileCount = 10000;
        private const int DefaultRetentionDays = 180;
        #endregion

        #region Properties
        [Category("로그 경로")]
        [DisplayName("로그 저장 경로")]
        public string LogDirectory { get; set; } = GetDefaultLogDirectory();

        [Category("로그 보관 정책")]
        [DisplayName("로그 파일 최대 크기(MB)")]
        public int MaximumFileSizeMB { get; set; } = DefaultMaximumFileSizeMB;

        [Category("로그 보관 정책")]
        [DisplayName("최대 백업 파일 개수")]
        public int MaxBackupFileCount { get; set; } = DefaultMaxBackupFileCount;

        [Category("로그 보관 정책")]
        [DisplayName("로그 보관 기간(일)")]
        public int RetentionDays { get; set; } = DefaultRetentionDays;
        #endregion

        #region Methods
        public LogConfig Normalize()
        {
            if (string.IsNullOrWhiteSpace(LogDirectory))
            {
                LogDirectory = GetDefaultLogDirectory();
            }

            LogDirectory = Environment.ExpandEnvironmentVariables(LogDirectory.Trim());
            if (!Path.IsPathRooted(LogDirectory))
            {
                LogDirectory = Path.Combine(
                    AppPathService.DataRootDirectory,
                    LogDirectory);
            }

            LogDirectory = Path.GetFullPath(LogDirectory);
            if (!string.Equals(
                    AppPathService.DataRootDirectory,
                    AppPathService.InstallationRootDirectory,
                    StringComparison.OrdinalIgnoreCase)
                && AppPathService.IsPathUnderInstallationRoot(LogDirectory))
            {
                LogDirectory = GetDefaultLogDirectory();
            }
            MaximumFileSizeMB = Math.Max(1, MaximumFileSizeMB);
            MaxBackupFileCount = Math.Max(1, MaxBackupFileCount);
            RetentionDays = Math.Max(1, RetentionDays);
            return this;
        }

        public override string ToString()
        {
            return LogDirectory;
        }

        private static string GetDefaultLogDirectory()
        {
            return AppPathService.LogRootDirectory;
        }
        #endregion
    }

    [XmlRoot("SYSTEM")]
    public class SystemStateConfig
    {
        #region Properties
        public string LastRecipe { get; set; } = "Default";
        public string LastRecipeUpdateTime { get; set; } = "";
        public string LastWorkspaceImagePath { get; set; } = "";
        public LogConfig LogConfig { get; set; } = new LogConfig();
        [Browsable(false)]
        public bool WorkbenchStartGuidePending { get; set; }
        public int WorkbenchLayoutVersion { get; set; }
        public double WorkbenchLeftWidth { get; set; }
        public double WorkbenchRightWidth { get; set; }
        public double WorkbenchBottomHeight { get; set; }
        public bool WorkbenchLeftCollapsed { get; set; }
        public bool WorkbenchRightCollapsed { get; set; }
        public bool WorkbenchBottomCollapsed { get; set; }
        public bool WorkbenchToolsCollapsed { get; set; }
        public int WorkbenchBottomTab { get; set; }
        public bool WorkbenchAutoRunEnabled { get; set; } = true;
        public string[] WorkbenchRecentRecipeNames { get; set; } = Array.Empty<string>();
        public string WorkbenchThemeName { get; set; } = "Dark";
        public string[] WorkbenchFavoriteTools { get; set; } = Array.Empty<string>();
        public string[] WorkbenchRecentTools { get; set; } = Array.Empty<string>();
        public bool WorkbenchToolPalettePinned { get; set; }
        #endregion

        #region Methods
        internal SystemStateConfig Copy()
        {
            SystemStateConfig copy = (SystemStateConfig)MemberwiseClone();
            copy.WorkbenchRecentRecipeNames = (string[])WorkbenchRecentRecipeNames?.Clone() ?? Array.Empty<string>();
            copy.WorkbenchFavoriteTools = (string[])WorkbenchFavoriteTools?.Clone() ?? Array.Empty<string>();
            copy.WorkbenchRecentTools = (string[])WorkbenchRecentTools?.Clone() ?? Array.Empty<string>();
            return copy;
        }
        #endregion
    }
}


