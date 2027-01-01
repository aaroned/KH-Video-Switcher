using Microsoft.WindowsAPICodePack.Shell;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;

namespace JW_Library_Focuser
{
    internal static class JwLibHelper
    {
        private const string JwLibProcessName = "JWLibrary";
        private const string JwLibSignLanguageProcessName = "JWLibrary.Forms.UWP";
        private const string MainWindowClassName = "ApplicationFrameWindow";
        private const string JwLibCaptionPrefix = "JW Library";

        // JW Library 26.12 and later
        private const string TauriWindowClassName = "Tauri Window";
        private const string TauriWindowCaption = "JW Library";
        private const string TauriYearTextChildClassName = "TAURI_DRAG_RESIZE_BORDERS";

        private static readonly log4net.ILog log = log4net.LogManager.GetLogger(System.Reflection.MethodBase.GetCurrentMethod().DeclaringType);

        public static void BringToFront()
        {
            try
            {
                if (log.IsInfoEnabled) log.Info("Attempting to bring JW Library to front");

                // PCs still on the previous version of JW Library fall through to the lookup below
                if (BringTauriToFront()) return;

                if (BringToFront(JwLibProcessName))
                {
                    if (log.IsInfoEnabled) log.Info("JW Library brought to front");
                }
                else
                {
                    if (log.IsInfoEnabled) log.Info("Attempting to bring JW Language to front");

                    if (BringToFront(JwLibSignLanguageProcessName))
                    {
                        if (log.IsInfoEnabled) log.Info("JW Language brought to front");
                    }
                    else
                    {
                        if (log.IsInfoEnabled) log.Info("Launching JW Library");
                        //Launch JW Library
                        //Process.Start(string.Format("https://www.jw.org/finder?srcid=jwlshare&wtlocale=E&prefer=lang&alias=meetings&date={0}", DateTime.Now.ToString("yyyyMMdd")));

                        // GUID taken from https://docs.microsoft.com/en-us/windows/win32/shell/knownfolderid
                        var FODLERID_AppsFolder = new Guid("{1e87508d-89c2-42f0-8a7e-645a0f50ca58}");
                        ShellObject appsFolder = (ShellObject)KnownFolderHelper.FromKnownFolderId(FODLERID_AppsFolder);

                        if (appsFolder == null)
                        {
                            if (log.IsInfoEnabled) log.Info("Apps Folder not found");
                            return;
                        }

                        var JWLibraryApp = ((IKnownFolder)appsFolder).Where(app => app.Name == "JW Library").FirstOrDefault();

                        if (JWLibraryApp == null)
                        {
                            if (log.IsInfoEnabled) log.Info("JW Library not found.");                            
                        }
                        else
                        {
                            if (log.IsInfoEnabled) log.Info($"Starting JW Library process: {JWLibraryApp.ParsingName}");
                            System.Diagnostics.Process.Start("explorer.exe", @" shell:appsFolder\" + JWLibraryApp.ParsingName);
                        }
                    }
                }
            }
            catch (Exception exc)
            {
                log.Error(exc.Message, exc);
                throw;
            }
        }

        private static bool BringTauriToFront()
        {
            try
            {
                var windows = new List<IntPtr>();
                var window = IntPtr.Zero;

                while ((window = LibHelperNativeMethods.FindWindowEx(IntPtr.Zero, window, TauriWindowClassName, TauriWindowCaption)) != IntPtr.Zero)
                {
                    windows.Add(window);
                }

                if (windows.Count == 0)
                {
                    if (log.IsInfoEnabled) log.Info($"Cannot find window with class: {TauriWindowClassName}. Checking for previous version of JW Library");
                    return false;
                }

                var yearText = FindYearTextWindow(windows);

                // Year text first, so the main window ends up with focus
                foreach (var w in windows.OrderByDescending(w => w == yearText))
                {
                    var name = w == yearText ? "year text" : "main";

                    if (LibHelperNativeMethods.IsIconic(w))
                    {
                        if (log.IsInfoEnabled) log.Info($"JW Library {name} window (handle:{w.ToInt64():X8}) is minimized. Restoring.");
                        LibHelperNativeMethods.ShowWindow(w, LibHelperNativeMethods.SW_RESTORE);
                    }

                    if (LibHelperNativeMethods.SetForegroundWindow(w))
                    {
                        if (log.IsInfoEnabled) log.Info($"JW Library {name} window (handle:{w.ToInt64():X8}) brought to foreground.");
                    }
                    else
                    {
                        if (log.IsInfoEnabled) log.Info($"Windows did not allow JW Library {name} window (handle:{w.ToInt64():X8}) to be brought to foreground.");
                    }
                }

                return true;
            }
            catch (Exception exc)
            {
                log.Error(exc.Message, exc);
                throw;
            }
        }

        // Returns IntPtr.Zero if the year text window cannot be identified
        private static IntPtr FindYearTextWindow(List<IntPtr> windows)
        {
            // Only the year text window has this child window
            var yearText = windows.FirstOrDefault(w =>
                LibHelperNativeMethods.FindWindowEx(w, IntPtr.Zero, TauriYearTextChildClassName, null) != IntPtr.Zero);

            if (yearText != IntPtr.Zero)
            {
                if (log.IsInfoEnabled) log.Info($"Found {windows.Count} JW Library window(s). Year text window identified by child window.");
                return yearText;
            }

            // Otherwise use the display selected in settings, if exactly one of the windows is on it
            if (windows.Count > 1)
            {
                var onTarget = windows.Where(w => ZoomLibHelper.IsTargetMonitor(
                    LibHelperNativeMethods.MonitorFromWindow(w, LibHelperNativeMethods.MONITOR_DEFAULTTONEAREST))).ToList();

                if (onTarget.Count == 1)
                {
                    if (log.IsInfoEnabled) log.Info($"Found {windows.Count} JW Library window(s). Year text window identified by display setting.");
                    return onTarget[0];
                }
            }

            if (log.IsInfoEnabled) log.Info($"Found {windows.Count} JW Library window(s). Year text window not identified.");
            return IntPtr.Zero;
        }

        private static bool BringToFront(string processName)
        {
            try
            {

                var p = Process.GetProcessesByName(processName).FirstOrDefault();
                if (p == null)
                {
                    if (log.IsInfoEnabled) log.Info($"Cannot find process: {processName}");
                    return false;
                }

                var desktopWindow = LibHelperNativeMethods.GetDesktopWindow();
                if (desktopWindow == IntPtr.Zero)
                {
                    if (log.IsInfoEnabled) log.Info("Cannot find desktop window.");
                    return false;
                }

                bool found = false;
                var prevWindow = IntPtr.Zero;

                while (!found)
                {
                    var mainWindow = LibHelperNativeMethods.FindWindowEx(desktopWindow, prevWindow, MainWindowClassName, null);
                    if (mainWindow == IntPtr.Zero)
                    {
                        break;
                    }

                    var sb = new StringBuilder(256);
                    LibHelperNativeMethods.GetWindowText(mainWindow, sb, 256);
                    var caption = sb.ToString();                    
                    if (caption.StartsWith(JwLibCaptionPrefix))
                    {
                        if (log.IsInfoEnabled) log.Info($"{processName} window (caption:{caption}) brought to foreground.");
                        LibHelperNativeMethods.SetForegroundWindow(mainWindow);
                        found = true;
                    }

                    prevWindow = mainWindow;
                }

                if (!found)
                {
                    if (log.IsInfoEnabled) log.Info($"Cannot find window for process: {processName}");
                }

                return found;
            }
            catch (Exception exc)
            {
                log.Error(exc.Message, exc);
                throw;
            }
        }
    }
}