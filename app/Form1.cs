using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Windows.Forms;

namespace VirtualCaptureCardApp
{
    public class Form1 : Form
    {
        private NumericUpDown numCapacity = null!;
        private NumericUpDown numCount = null!;
        private Button btnOk = null!;
        private Button btnRemoveAll = null!;
        private Label lblStatus = null!;

        private const string HardwareId = "ROOT\\VirtualCaptureCard";
        private const uint DICD_GENERATE_ID = 0x00000001;
        private const uint SPDRP_HARDWAREID = 0x00000001;
        private const uint DIF_REMOVE = 0x00000005;
        private const uint DIF_REGISTERDEVICE = 0x00000019;
        private const uint DIGCF_ALLCLASSES = 0x00000004;
        private const uint INSTALLFLAG_FORCE = 0x00000001;

        [StructLayout(LayoutKind.Sequential)]
        private struct SP_DEVINFO_DATA
        {
            public uint cbSize;
            public Guid ClassGuid;
            public uint DevInst;
            public IntPtr Reserved;
        }

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetupDiGetINFClassW(
            string InfName,
            ref Guid ClassGuid,
            StringBuilder ClassName,
            uint ClassNameSize,
            out uint RequiredSize);

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern IntPtr SetupDiCreateDeviceInfoList(
            ref Guid ClassGuid,
            IntPtr hwndParent);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetupDiCreateDeviceInfoW(
            IntPtr DeviceInfoSet,
            string DeviceName,
            ref Guid ClassGuid,
            string? DeviceDescription,
            IntPtr hwndParent,
            uint CreationFlags,
            ref SP_DEVINFO_DATA DeviceInfoData);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetupDiSetDeviceRegistryPropertyW(
            IntPtr DeviceInfoSet,
            ref SP_DEVINFO_DATA DeviceInfoData,
            uint Property,
            byte[] PropertyBuffer,
            uint PropertyBufferSize);

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern bool SetupDiCallClassInstaller(
            uint InstallFunction,
            IntPtr DeviceInfoSet,
            ref SP_DEVINFO_DATA DeviceInfoData);

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern bool SetupDiDestroyDeviceInfoList(IntPtr DeviceInfoSet);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr SetupDiGetClassDevsW(
            IntPtr ClassGuid,
            string? Enumerator,
            IntPtr hwndParent,
            uint Flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern bool SetupDiEnumDeviceInfo(
            IntPtr DeviceInfoSet,
            uint MemberIndex,
            ref SP_DEVINFO_DATA DeviceInfoData);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetupDiGetDeviceRegistryPropertyW(
            IntPtr DeviceInfoSet,
            ref SP_DEVINFO_DATA DeviceInfoData,
            uint Property,
            out uint PropertyRegDataType,
            byte[]? PropertyBuffer,
            uint PropertyBufferSize,
            out uint RequiredSize);

        [DllImport("newdev.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool UpdateDriverForPlugAndPlayDevicesW(
            IntPtr hwndParent,
            string HardwareId,
            string FullInfPath,
            uint InstallFlags,
            out bool bRebootRequired);

        public Form1()
        {
            InitializeUi();
            Shown += (_, _) => CheckTestSigningOnStartup();
        }

        private void InitializeUi()
        {
            Text = "Virtual Capture Card Oluşturucu";
            Size = new Size(430, 240);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;

            var lblCap = new Label { Text = "Depolama / Kapasite Etiketi (GB):", Location = new Point(20, 24), AutoSize = true };
            numCapacity = new NumericUpDown { Location = new Point(240, 20), Width = 140, Minimum = 1, Maximum = 4096, Value = 1 };

            var lblCnt = new Label { Text = "Oluşturulacak Kart Sayısı:", Location = new Point(20, 64), AutoSize = true };
            numCount = new NumericUpDown { Location = new Point(240, 60), Width = 140, Minimum = 1, Maximum = 8, Value = 1 };

            btnOk = new Button { Text = "Tamam", Location = new Point(20, 108), Width = 170, Height = 34 };
            btnOk.Click += BtnOk_Click;

            btnRemoveAll = new Button { Text = "Tümünü Kaldır", Location = new Point(210, 108), Width = 170, Height = 34 };
            btnRemoveAll.Click += BtnRemoveAll_Click;

            lblStatus = new Label { Text = "Hazır.", Location = new Point(20, 158), Size = new Size(360, 35), ForeColor = Color.DimGray };

            Controls.AddRange(new Control[] { lblCap, numCapacity, lblCnt, numCount, btnOk, btnRemoveAll, lblStatus });
        }

        private void CheckTestSigningOnStartup()
        {
            try
            {
                var psi = new ProcessStartInfo("bcdedit", "/enum {current}")
                {
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                string output = proc?.StandardOutput.ReadToEnd() ?? "";
                proc?.WaitForExit();

                bool enabled = output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                    .Any(l => l.Contains("testsigning", StringComparison.OrdinalIgnoreCase) &&
                              l.Contains("Yes", StringComparison.OrdinalIgnoreCase));

                if (!enabled)
                {
                    var res = MessageBox.Show(
                        "Sürücünün yüklenebilmesi için Windows Test İmzalama (Test Signing) modu aktif olmalıdır.\nŞimdi etkinleştirilsin mi?",
                        "Test İmzalama Gerekli",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Warning);

                    if (res == DialogResult.Yes)
                    {
                        Process.Start(new ProcessStartInfo("bcdedit", "/set testsigning on")
                        {
                            UseShellExecute = false,
                            CreateNoWindow = true
                        })?.WaitForExit();
                    }
                }
            }
            catch { }
        }

        private string ExtractDriverFiles()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "VirtualCaptureCardDriver");
            Directory.CreateDirectory(tempDir);

            var asm = Assembly.GetExecutingAssembly();
            string[] resources = asm.GetManifestResourceNames();

            foreach (string fileName in new[] { "VirtualCaptureCard.sys", "VirtualCaptureCard.inf", "VirtualCaptureCard.cat" })
            {
                string? resName = resources.FirstOrDefault(r => r.EndsWith(fileName, StringComparison.OrdinalIgnoreCase));
                if (resName == null)
                    throw new FileNotFoundException($"Gömülü sürücü dosyası bulunamadı: {fileName}");

                using Stream s = asm.GetManifestResourceStream(resName)!;
                using FileStream fs = File.Create(Path.Combine(tempDir, fileName));
                s.CopyTo(fs);
            }

            return tempDir;
        }

        private void InstallTestCertificate(string catPath)
        {
#pragma warning disable SYSLIB0057
            var baseCert = X509Certificate.CreateFromSignedFile(catPath);
#pragma warning restore SYSLIB0057
            using var cert = new X509Certificate2(baseCert);

            foreach (var storeName in new[] { StoreName.Root, StoreName.TrustedPublisher })
            {
                using var store = new X509Store(storeName, StoreLocation.LocalMachine);
                store.Open(OpenFlags.ReadWrite);
                if (!store.Certificates.Contains(cert))
                {
                    store.Add(cert);
                }
            }
        }

        private void InstallSingleCaptureCard(string infPath)
        {
            Guid classGuid = Guid.Empty;
            var className = new StringBuilder(64);
            if (!SetupDiGetINFClassW(infPath, ref classGuid, className, (uint)className.Capacity, out _))
            {
                int err = Marshal.GetLastWin32Error();
                throw new Exception($"SetupDiGetINFClassW başarısız: {err} (0x{err:X8})");
            }

            IntPtr devInfoSet = SetupDiCreateDeviceInfoList(ref classGuid, IntPtr.Zero);
            if (devInfoSet == new IntPtr(-1))
            {
                int err = Marshal.GetLastWin32Error();
                throw new Exception($"SetupDiCreateDeviceInfoList başarısız: {err} (0x{err:X8})");
            }

            try
            {
                var devInfoData = new SP_DEVINFO_DATA { cbSize = (uint)Marshal.SizeOf<SP_DEVINFO_DATA>() };

                if (!SetupDiCreateDeviceInfoW(devInfoSet, className.ToString(), ref classGuid, null, IntPtr.Zero, DICD_GENERATE_ID, ref devInfoData))
                {
                    int err = Marshal.GetLastWin32Error();
                    throw new Exception($"SetupDiCreateDeviceInfoW başarısız: {err} (0x{err:X8})");
                }

                byte[] hwIdBytes = Encoding.Unicode.GetBytes(HardwareId + "\0\0");
                if (!SetupDiSetDeviceRegistryPropertyW(devInfoSet, ref devInfoData, SPDRP_HARDWAREID, hwIdBytes, (uint)hwIdBytes.Length))
                {
                    int err = Marshal.GetLastWin32Error();
                    throw new Exception($"SetupDiSetDeviceRegistryPropertyW başarısız: {err} (0x{err:X8})");
                }

                if (!SetupDiCallClassInstaller(DIF_REGISTERDEVICE, devInfoSet, ref devInfoData))
                {
                    int err = Marshal.GetLastWin32Error();
                    throw new Exception($"DIF_REGISTERDEVICE başarısız: {err} (0x{err:X8})");
                }

                if (!UpdateDriverForPlugAndPlayDevicesW(IntPtr.Zero, HardwareId, infPath, INSTALLFLAG_FORCE, out _))
                {
                    int err = Marshal.GetLastWin32Error();
                    SetupDiCallClassInstaller(DIF_REMOVE, devInfoSet, ref devInfoData);
                    throw new Exception($"Sürücü yükleme başarısız: {err} (0x{err:X8})");
                }
            }
            finally
            {
                SetupDiDestroyDeviceInfoList(devInfoSet);
            }
        }

        private void BtnOk_Click(object? sender, EventArgs e)
        {
            btnOk.Enabled = false;
            btnRemoveAll.Enabled = false;
            lblStatus.ForeColor = Color.DarkBlue;
            lblStatus.Text = "Sürücü hazırlanıyor ve aygıt oluşturuluyor...";
            Application.DoEvents();

            try
            {
                string driverDir = ExtractDriverFiles();
                string infPath = Path.Combine(driverDir, "VirtualCaptureCard.inf");
                string catPath = Path.Combine(driverDir, "VirtualCaptureCard.cat");

                InstallTestCertificate(catPath);

                int count = (int)numCount.Value;
                for (int i = 0; i < count; i++)
                {
                    InstallSingleCaptureCard(infPath);
                }

                lblStatus.ForeColor = Color.DarkGreen;
                lblStatus.Text = $"{count} adet USB HDMI Capture Card ({numCapacity.Value} GB) başarıyla tanımlandı!";
            }
            catch (Exception ex)
            {
                lblStatus.ForeColor = Color.DarkRed;
                lblStatus.Text = "Kurulum başarısız.";
                MessageBox.Show($"Kurulum hatası:\n{ex.Message}", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                btnOk.Enabled = true;
                btnRemoveAll.Enabled = true;
            }
        }

        private void BtnRemoveAll_Click(object? sender, EventArgs e)
        {
            try
            {
                IntPtr devInfoSet = SetupDiGetClassDevsW(IntPtr.Zero, "ROOT", IntPtr.Zero, DIGCF_ALLCLASSES);
                if (devInfoSet == new IntPtr(-1)) return;

                int removed = 0;
                try
                {
                    uint index = 0;
                    var devInfoData = new SP_DEVINFO_DATA { cbSize = (uint)Marshal.SizeOf<SP_DEVINFO_DATA>() };

                    while (SetupDiEnumDeviceInfo(devInfoSet, index++, ref devInfoData))
                    {
                        SetupDiGetDeviceRegistryPropertyW(devInfoSet, ref devInfoData, SPDRP_HARDWAREID, out _, null, 0, out uint reqSize);
                        if (reqSize == 0) continue;

                        byte[] buf = new byte[reqSize];
                        if (SetupDiGetDeviceRegistryPropertyW(devInfoSet, ref devInfoData, SPDRP_HARDWAREID, out _, buf, reqSize, out _))
                        {
                            string hwIds = Encoding.Unicode.GetString(buf);
                            if (hwIds.Contains(HardwareId, StringComparison.OrdinalIgnoreCase))
                            {
                                if (SetupDiCallClassInstaller(DIF_REMOVE, devInfoSet, ref devInfoData))
                                    removed++;
                            }
                        }
                    }
                }
                finally
                {
                    SetupDiDestroyDeviceInfoList(devInfoSet);
                }

                lblStatus.ForeColor = Color.DarkGreen;
                lblStatus.Text = $"{removed} adet sanal capture kart kaldırıldı.";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Kaldırma hatası:\n{ex.Message}", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}