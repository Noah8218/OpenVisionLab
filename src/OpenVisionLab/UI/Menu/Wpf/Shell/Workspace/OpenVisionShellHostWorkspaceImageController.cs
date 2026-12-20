using OpenVisionLab.Core;
using OpenVisionLab.ImageSpace.Core;
using OpenVisionLab.Logging;
using OpenVisionLab.Logging.Model;
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace OpenVisionLab
{
    internal sealed class OpenVisionShellHostWorkspaceImageController
    {
        private readonly ApplicationRuntimeContext runtimeContext;
        private readonly IDisplayManager displayManager;
        private readonly OpenVisionShellHostDocumentController documentController;
        private readonly Action setDirectRunPending;
        private readonly Action refreshRows;
        private readonly Action refreshCommandCanExecute;
        private readonly Action refreshDirectRouteText;
        private readonly Action<Bitmap, string> workspaceInputChanged;

        public OpenVisionShellHostWorkspaceImageController(
            ApplicationRuntimeContext runtimeContext,
            IDisplayManager displayManager,
            OpenVisionShellHostDocumentController documentController,
            Action setDirectRunPending,
            Action refreshRows,
            Action refreshCommandCanExecute,
            Action refreshDirectRouteText,
            Action<Bitmap, string> workspaceInputChanged = null)
        {
            this.runtimeContext = runtimeContext ?? throw new ArgumentNullException(nameof(runtimeContext));
            this.displayManager = displayManager ?? throw new ArgumentNullException(nameof(displayManager));
            this.documentController = documentController ?? throw new ArgumentNullException(nameof(documentController));
            this.setDirectRunPending = setDirectRunPending ?? throw new ArgumentNullException(nameof(setDirectRunPending));
            this.refreshRows = refreshRows ?? throw new ArgumentNullException(nameof(refreshRows));
            this.refreshCommandCanExecute = refreshCommandCanExecute ?? throw new ArgumentNullException(nameof(refreshCommandCanExecute));
            this.refreshDirectRouteText = refreshDirectRouteText ?? throw new ArgumentNullException(nameof(refreshDirectRouteText));
            this.workspaceInputChanged = workspaceInputChanged;
        }

        public void RememberWorkspaceImagePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                return;
            }

            string normalized = Path.GetFullPath(path);
            SystemState system = runtimeContext.Global.System;
            if (string.Equals(
                    system.LastWorkspaceImagePath,
                    normalized,
                    StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            system.LastWorkspaceImagePath = normalized;
            system.SaveConfig();
        }

        public bool LoadImage(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                return false;
            }

            WorkspaceImageProblem problem = OpenVisionWorkspaceImageAdmission.Check(path, out _, out _);
            if (problem != WorkspaceImageProblem.None)
            {
                OVLog.Write(LogCategory.Main, LogLevel.Error, "Workspace image rejected before decode: " + problem, path);
                return false;
            }

            Bitmap image;
            try
            {
                image = LoadWorkspaceBitmap(path);
            }
            catch (Exception ex)
            {
                OVLog.Write(
                    LogCategory.Main,
                    LogLevel.Error,
                    "Workspace image load failed.",
                    path,
                    ex);
                return false;
            }

            ApplyMainLayerImage(image, disposeAfterApply: true, sourcePath: path);
            return true;
        }

        private static Bitmap LoadWorkspaceBitmap(string path)
        {
            // GDI+ expands true Gray8 PNGs to ARGB. Preserve their samples without
            // treating palette, transparent or RGB images as grayscale by appearance.
            if (string.Equals(Path.GetExtension(path), ".png", StringComparison.OrdinalIgnoreCase))
            {
                using var input = File.OpenRead(path);
                var frame = System.Windows.Media.Imaging.BitmapFrame.Create(input,
                    System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat |
                    System.Windows.Media.Imaging.BitmapCreateOptions.IgnoreColorProfile,
                    System.Windows.Media.Imaging.BitmapCacheOption.None);
                if (frame.Decoder is System.Windows.Media.Imaging.PngBitmapDecoder
                    && frame.Format == System.Windows.Media.PixelFormats.Gray8)
                {
                    if ((long)frame.PixelWidth * frame.PixelHeight > OpenVisionWorkspaceImageAdmission.MaxPixels)
                        throw new InvalidDataException("The PNG exceeds the workspace pixel limit.");
                    using var gray = new OpenCvSharp.Mat(frame.PixelHeight, frame.PixelWidth, OpenCvSharp.MatType.CV_8UC1);
                    frame.CopyPixels(System.Windows.Int32Rect.Empty, gray.Data,
                        checked(frame.PixelWidth * frame.PixelHeight), frame.PixelWidth);
                    return OpenVisionLab.Common.BitmapImageConverter.ToBitmap(gray);
                }
            }

            return new Bitmap(path);
        }

        internal Bitmap CaptureMainInput()
        {
            using ImageSpaceImageLease input = displayManager.ImageSpace?.AcquireImage("Main");
            return CloneBitmapForLayer(input?.Image);
        }

        internal void RestoreMainInput(Bitmap image, string path) => ApplyMainLayerImage(image, disposeAfterApply: false, sourcePath: path);

        public void ApplyMainLayerImage(Bitmap image, bool disposeAfterApply, string sourcePath = null)
        {
            if (image == null)
            {
                return;
            }

            try
            {
                displayManager.CreateLayerDisplay(ImageSpaceFrame.Borrow(image), "Main", false);
                using (ImageSpaceImageLease input = displayManager.ImageSpace?.AcquireImage("Main"))
                {
                    workspaceInputChanged?.Invoke(input?.Image, sourcePath);
                }
                displayManager.SelectedItem = "Main";
                displayManager.ActivateLayer("Main");
                OpenVisionNativeToolDocument activeDocument = documentController.ActiveNativeDocument;
                activeDocument?.InvalidatePreviewResultForInputChange();
                activeDocument?.RefreshLayerState();
                documentController.RefreshPipelineReviewInputLayerState();
                setDirectRunPending();
                refreshRows();
                refreshCommandCanExecute();
                refreshDirectRouteText();
            }
            finally
            {
                if (disposeAfterApply)
                {
                    image.Dispose();
                }
            }
        }

        public void ClearWorkspaceInput()
        {
            if (displayManager is not DisplayManagerService service) { return; }
            service.RemoveLayerDisplay("Main");
            workspaceInputChanged?.Invoke(null, null);
            documentController.ActiveNativeDocument?.InvalidatePreviewResultForInputChange();
            documentController.ActiveNativeDocument?.RefreshLayerState();
            documentController.RefreshPipelineReviewInputLayerState();
            setDirectRunPending();
            refreshRows();
            refreshCommandCanExecute();
            refreshDirectRouteText();
        }

        public static Bitmap CloneBitmapForLayer(Bitmap image)
        {
            if (image == null)
            {
                return null;
            }

            try
            {
                return image.Clone(new Rectangle(0, 0, image.Width, image.Height), image.PixelFormat);
            }
            catch
            {
                return new Bitmap(image);
            }
        }
    }
}
