using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Security.Cryptography;
using System.Windows.Forms;
using PlainWinForms.Dependency;

namespace PlainWinForms;

// Deliberately has no TextForms reference. The same source builds for CLR 4 and modern .NET.
internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using var form = new Form { Text = "Plain WinForms", ClientSize = new Size(330, 150), AutoScaleMode = AutoScaleMode.None };
        var input = new TextBox { Location = new Point(12, 12), Width = 260, TabIndex = 0 };
        var greet = new Button { Text = "Greet", Location = new Point(12, 45), TabIndex = 1 };
        var label = new Label { Text = "Ready", Location = new Point(12, 80), Width = 300 };
        var close = new Button { Text = "Close", Location = new Point(120, 45), TabIndex = 2 };
        bool legacyImagesLoaded = false;
        bool layoutResourcesLoaded = false;
        bool unsupportedResourcesRejected = false;
        bool legacyMutexCreated = false;
        bool legacyMutexAclPreserved = false;
        bool legacyProtectedMemoryRoundTrip = false;
#if NETFRAMEWORK
        byte[] originalMemory = Enumerable.Range(0, 32).Select(value => (byte)value).ToArray();
        byte[] protectedMemory = (byte[])originalMemory.Clone();
        ProtectedMemory.Protect(protectedMemory, MemoryProtectionScope.SameProcess);
        bool memoryEncrypted = !protectedMemory.SequenceEqual(originalMemory);
        ProtectedMemory.Unprotect(protectedMemory, MemoryProtectionScope.SameProcess);
        legacyProtectedMemoryRoundTrip = memoryEncrypted && protectedMemory.SequenceEqual(originalMemory);
        var mutexSecurity = new MutexSecurity();
        SecurityIdentifier user = WindowsIdentity.GetCurrent().User!;
        const MutexRights rights = MutexRights.Synchronize | MutexRights.Modify;
        mutexSecurity.AddAccessRule(new MutexAccessRule(user, rights, AccessControlType.Allow));
        using (var mutex = new Mutex(false, "Local\\TextFormsRunner-" + Guid.NewGuid(), out bool created, mutexSecurity))
        {
            legacyMutexCreated = created;
            uint error = GetSecurityInfo(mutex.SafeWaitHandle.DangerousGetHandle(), 6, 4,
                out _, out _, out _, out _, out IntPtr descriptor);
            if (error == 0)
            {
                try
                {
                    int length = checked((int)GetSecurityDescriptorLength(descriptor));
                    var bytes = new byte[length];
                    Marshal.Copy(descriptor, bytes, 0, length);
                    var actual = new RawSecurityDescriptor(bytes, 0);
                    legacyMutexAclPreserved = actual.DiscretionaryAcl?.Count == 1
                        && actual.DiscretionaryAcl[0] is CommonAce ace && ace.SecurityIdentifier == user
                        && ace.AceQualifier == AceQualifier.AccessAllowed && ace.AccessMask == (int)rights;
                }
                finally { LocalFree(descriptor); }
            }
        }
        var resources = new System.Resources.ResourceManager("PlainWinForms.Program", typeof(Program).Assembly);
        greet.Image = (Bitmap)resources.GetObject("Sample.Image")!;
        form.Icon = (Icon)resources.GetObject("Sample.Icon")!;
        legacyImagesLoaded = greet.Image.Size == new Size(2, 2) && form.Icon.Size == new Size(2, 2)
            && resources.GetString("Message") == "Legacy image resources loaded";
        var localizedLabel = new Label();
        var componentResources = new System.ComponentModel.ComponentResourceManager(typeof(Program));
        componentResources.ApplyResources(localizedLabel, "applyLabel");
        form.Controls.Add(localizedLabel);
        using (var stream = typeof(Program).Assembly.GetManifestResourceStream("PlainWinForms.Program.resources"))
        using (var reader = new System.Resources.ResourceReader(stream!))
        {
            int count = 0;
            foreach (System.Collections.DictionaryEntry entry in reader)
                if (entry.Value != null) count++;
            layoutResourcesLoaded = count == 11 && localizedLabel.Text == "Localized label"
                && localizedLabel.Location == new Point(12, 110) && localizedLabel.Size == new Size(210, 30)
                && localizedLabel.Font.Bold && localizedLabel.Padding == new Padding(1, 2, 3, 4)
                && localizedLabel.TextAlign == ContentAlignment.MiddleRight
                && (SizeF)resources.GetObject("Sample.Scale")! == new SizeF(7, 15)
                && (ImeMode)resources.GetObject("Sample.ImeMode")! == ImeMode.Off;
        }
        var unsupported = new System.Resources.ResourceManager("PlainWinForms.Unsupported", typeof(Program).Assembly);
        try { unsupported.GetObject("Version"); }
        catch (NotSupportedException) { unsupportedResourcesRejected = true; }
#endif
        greet.Click += (_, _) => label.Text = Greeting.For(input.Text);
        close.Click += (_, _) => form.Close();
        form.Controls.AddRange(new Control[] { input, greet, label, close });
        form.ActiveControl = input;
        form.CancelButton = close;
        bool nativeHandle = form.IsHandleCreated || form.Controls.Cast<Control>().Any(control => control.IsHandleCreated);
        form.HandleCreated += (_, _) => nativeHandle = true;
        foreach (Control control in form.Controls) control.HandleCreated += (_, _) => nativeHandle = true;
        bool contextClosed = false;
        bool threadExit = false;
        if (args.Contains("--context"))
        {
            using var context = new TrackingContext(form, () => contextClosed = true);
            context.ThreadExit += (_, _) => threadExit = true;
            Application.Run(context);
        }
        else if (args.Contains("--no-main-form"))
        {
            form.FormClosed += (_, _) => Application.ExitThread();
            form.Show();
            Application.Run();
        }
        else Application.Run(form);

        int result = Array.IndexOf(args, "--result");
        if (result >= 0)
            File.WriteAllLines(args[result + 1], new[]
            {
                label.Text,
                "NativeHandle=" + nativeHandle,
                "LegacyImagesLoaded=" + legacyImagesLoaded,
                "LayoutResourcesLoaded=" + layoutResourcesLoaded,
                "UnsupportedResourcesRejected=" + unsupportedResourcesRejected,
                "UnsafeBinaryFormatter=" + (AppContext.TryGetSwitch("System.Runtime.Serialization.EnableUnsafeBinaryFormatterSerialization", out bool unsafeFormatter) && unsafeFormatter),
                "LegacyMutexCreated=" + legacyMutexCreated,
                "LegacyMutexAclPreserved=" + legacyMutexAclPreserved,
                "LegacyProtectedMemoryRoundTrip=" + legacyProtectedMemoryRoundTrip,
                "Apartment=" + Thread.CurrentThread.GetApartmentState(),
                "RuntimeMajor=" + Environment.Version.Major,
                "ContextClosed=" + contextClosed,
                "ThreadExit=" + threadExit,
                "BaseDirectory=" + AppContext.BaseDirectory,
                "Arguments=" + string.Join("|", args),
                "CommandLine=" + string.Join("|", Environment.GetCommandLineArgs()),
            });
        return 17;
    }

    private sealed class TrackingContext(Form form, Action onClosed) : ApplicationContext(form)
    {
        protected override void OnMainFormClosed(object? sender, EventArgs e)
        {
            onClosed();
            base.OnMainFormClosed(sender, e);
        }
    }

#if NETFRAMEWORK
    [DllImport("advapi32.dll")]
    private static extern uint GetSecurityInfo(IntPtr handle, int type, uint information,
        out IntPtr owner, out IntPtr group, out IntPtr dacl, out IntPtr sacl, out IntPtr descriptor);
    [DllImport("advapi32.dll")]
    private static extern uint GetSecurityDescriptorLength(IntPtr descriptor);
    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr memory);
#endif

}
