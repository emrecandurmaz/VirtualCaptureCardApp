using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace VirtualCaptureCardApp
{
    public class Form1 : Form
    {
        private NumericUpDown numStorageGb;
        private NumericUpDown numDeviceCount;
        private Button btnConfirm;
        private Button btnRemove;
        private Label lblStatus;

        private const string HardwareId = "ROOT\\VirtualCaptureCard";
        private static readonly Guid MediaClassGuid = new Guid("4d36e96c-e325-11ce-bfc1-08002be10318");

        public Form1()
        {
            InitializeLayout();
        }

        private void InitializeLayout()
        {
            Text = "Virtual Capture Card Oluşturucu";
            Size = new Size(420, 260);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;

            Label lblStorage = new Label
            {
                Text = "Depolama / Kapasite Etiketi (GB):",
                Location = new Point(25, 28),
                AutoSize = true
            };

            numStorageGb = new NumericUpDown
            {
                Location = new Point(240, 25),
                Width = 130,
                Minimum = 1,
                Maximum = 4096,
                Value = 64
            };

            Label lblCount = new Label
            {
                Text = "Oluşturulacak Kart Sayısı (Adet):",
                Location = new Point(25, 68),
                AutoSize = true
            };

            numDeviceCount = new NumericUpDown
            {
                Location = new Point(240, 65),
                Width = 130,
                Minimum = 1,
                Maximum = 16,
                Value = 1
            };

            btnConfirm = new Button
            {
                Text = "Tamam",
                Location = new Point(25, 115),
                Width = 165,
                Height = 38,
                BackColor = Color.FromArgb(0, 120, 215),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            btnConfirm.Click += BtnConfirm_Click;

            btnRemove = new Button
            {
                Text = "Tümünü Kaldır",
                Location = new Point(205, 115),
                Width = 165,
                Height = 38
            };
            btnRemove.Click += BtnRemove_Click;

            lblStatus = new Label
            {
                Text = "Hazır. Değerleri girip Tamam'a basın.",
                Location = new Point(25, 170),
                Size = new Size(345, 40),
                ForeColor = Color.DimGray
            };

            Controls.AddRange(new Control[] { lblStorage, numStorageGb, lblCount, numDeviceCount, btnConfirm, btnRemove, lblStatus });
        }

        private void BtnConfirm_Click(object sender, EventArgs e)
        {
            if (!IsTestSigningEnabled())
            {
                var res = MessageBox.Show(
                    "Çekirdek sürücüsü için Windows Test İmzalama modu kapalı görünüyor.\n\nŞimdi otomatik açılsın mı? (Bilgisayarın yeniden başlatılması gerekir)",
                    "Test İmzalama Gerekli",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);

                if (res == DialogResult.Yes)
                {
                    RunCommand("bcdedit.exe", "/set testsigning on");
                    MessageBox.Show("Test İmzalama açıldı. Lütfen bilgisayarı yeniden başlatıp uygulamayı tekrar çalıştırın.", "Bilgi");
                }
                return;
            }

            try
            {
                btnConfirm.Enabled = false;
                lblStatus.Text = "Sürücü dosyaları hazırlanıyor...";
                Application.DoEvents();

                string tempDir = Path.Combine(Path.GetTempPath(), "VirtualCaptureCardPkg");
                Directory.CreateDirectory(tempDir);

                ExtractEmbeddedResource("VirtualCaptureCard.sys", Path.Combine(tempDir, "VirtualCaptureCard.sys"));
                ExtractEmbeddedResource("VirtualCaptureCard.inf", Path.Combine(tempDir, "VirtualCaptureCard.inf"));
                ExtractEmbeddedResource("VirtualCaptureCard.cat", Path.Combine(tempDir, "VirtualCaptureCard.cat"));

                string infPath = Path.Combine(tempDir, "VirtualCaptureCard.inf");
                int storageGb = (int)numStorageGb.Value;
                int count = (int)numDeviceCount.Value;

                for (int i = 0; i < count; i++)
                {
                    lblStatus.Text = $"Sanal capture kart kuruluyor ({i + 1}/{count})...";
                    Application.DoEvents();

                    string friendlyName = count > 1
                        ? $"USB HDMI Capture Card ({storageGb} GB) #{i + 1}"
                        : $"USB HDMI Capture Card ({storageGb} GB)";

                    InstallVirtualDevice(infPath, friendlyName);
                }

                lblStatus.ForeColor = Color.DarkGreen;
                lblStatus.Text = $"{count} adet sanal capture kart ({storageGb} GB) başarıyla tanımlandı!";
                MessageBox.Show("İşlem tamamlandı! Aygıt Yöneticisi ve tüm uygulamalarda aktif olarak görebilirsiniz.", "Başarılı", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                lblStatus.ForeColor = Color.DarkRed;
                lblStatus.Text = "Hata: " + ex.Message;
                MessageBox.Show("Kurulum hatası:\n" + ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                btnConfirm.Enabled = true;
            }
        }

        private void BtnRemove_Click(object sender, EventArgs e)
        {
            try
            {
                int removed = RemoveAllVirtualDevices();
                lblStatus.ForeColor = Color.DimGray;
                lblStatus.Text = $"{removed} adet sanal capture kart sistemden kaldırıldı.";
            }
            catch (Exception ex)
            {
                MessageBox.Show("Kaldırma hatası: " + ex.Message);
            }
        }

        private void ExtractEmbeddedResource(string fileName, string outputPath)
        {
            var assembly = Assembly.GetExecutingAssembly();
            foreach (string resName in assembly.GetManifestResourceNames())
            {
                if (resName.EndsWith(fileName, StringComparison.OrdinalIgnoreCase))
                {
                    using (Stream stream = assembly.GetManifestResourceStream(resName))
                    using (FileStream fs = new FileStream(outputPath, FileMode.Create, FileAccess.Write))
                    {
                        stream.CopyTo(fs);
                    }
                    return;
                }
            }
            throw new FileNotFoundException($"Gömülü kaynak bulunamadı: {fileName}");
        }

        private bool IsTestSigningEnabled()
        {
            string output = RunCommand("bcdedit.exe", "/enum {current}");
            return output.IndexOf("testsigning", StringComparison.OrdinalIgnoreCase) >= 0 &&
                   output.IndexOf("Yes", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private string RunCommand(string fileName, string args)
        {
            var psi = new ProcessStartInfo(fileName, args)
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using (var proc = Process.Start(psi))
            {
                string output = proc.StandardOutput.ReadToEnd();
                proc.WaitForExit();
                return output;
            }
        }

        private void InstallVirtualDevice(string infPath, string friendlyName)
        {
            Guid classGuid = MediaClassGuid;
            IntPtr devInfoSet = SetupDiCreateDeviceInfoList(ref classGuid, IntPtr.Zero);
            if (devInfoSet == new IntPtr(-1))
                throw new Exception("SetupDiCreateDeviceInfoList başarısız: " + Marshal.GetLastWin32Error());

            try
            {
                SP_DEVINFO_DATA devInfoData = new SP_DEVINFO_DATA();
                devInfoData.cbSize = Marshal.SizeOf(typeof(SP_DEVINFO_DATA));

                if (!SetupDiCreateDeviceInfoW(devInfoSet, "MEDIA", ref classGuid, friendlyName, IntPtr.Zero, 0x00000002, ref devInfoData))
                    throw new Exception("SetupDiCreateDeviceInfoW başarısız: " + Marshal.GetLastWin32Error());

                byte[] hwIdBytes = Encoding.Unicode.GetBytes(HardwareId + "\0\0");
                if (!SetupDiSetDeviceRegistryPropertyW(devInfoSet, ref devInfoData, 0x00000001, hwIdBytes, hwIdBytes.Length))
                    throw new Exception("HardwareID atanamadı: " + Marshal.GetLastWin32Error());

                if (!SetupDiCallClassInstaller(0x00000019, devInfoSet, ref devInfoData))
                    throw new Exception("Aygıt kaydedilemedi: " + Marshal.GetLastWin32Error());

                if (!UpdateDriverForPlugAndPlayDevicesW(IntPtr.Zero, HardwareId, infPath, 0x00000001, out _))
                    throw new Exception("Sürücü bağlanamadı (Kod: " + Marshal.GetLastWin32Error() + ")");

                byte[] nameBytes = Encoding.Unicode.GetBytes(friendlyName + "\0");
                SetupDiSetDeviceRegistryPropertyW(devInfoSet, ref devInfoData, 0x0000000C, nameBytes, nameBytes.Length);
            }
            finally
            {
                SetupDiDestroyDeviceInfoList(devInfoSet);
            }
        }

        private int RemoveAllVirtualDevices()
        {
            Guid classGuid = MediaClassGuid;
            IntPtr devInfoSet = SetupDiGetClassDevsW(ref classGuid, "ROOT", IntPtr.Zero, 0x00000002);
            if (devInfoSet == new IntPtr(-1)) return 0;

            int removedCount = 0;
            try
            {
                SP_DEVINFO_DATA devInfoData = new SP_DEVINFO_DATA();
                devInfoData.cbSize = Marshal.SizeOf(typeof(SP_DEVINFO_DATA));

                for (uint i = 0; SetupDiEnumDeviceInfo(devInfoSet, i, ref devInfoData); i++)
                {
                    byte[] buffer = new byte[512];
                    if (SetupDiGetDeviceRegistryPropertyW(devInfoSet, ref devInfoData, 0x00000001, out _, buffer, buffer.Length, out _))
                    {
                        string hwId = Encoding.Unicode.GetString(buffer).TrimEnd('\0');
                        if (hwId.IndexOf(HardwareId, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            if (SetupDiCallClassInstaller(0x00000005, devInfoSet, ref devInfoData))
                                removedCount++;
                        }
                    }
                }
            }
            finally
            {
                SetupDiDestroyDeviceInfoList(devInfoSet);
            }
            return removedCount;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SP_DEVINFO_DATA
        {
            public int cbSize;
            public Guid ClassGuid;
            public uint DevInst;
            public IntPtr Reserved;
        }

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern IntPtr SetupDiCreateDeviceInfoList(ref Guid ClassGuid, IntPtr hwndParent);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetupDiCreateDeviceInfoW(IntPtr DeviceInfoSet, string DeviceName, ref Guid ClassGuid, string DeviceDescription, IntPtr hwndParent, uint CreationFlags, ref SP_DEVINFO_DATA DeviceInfoData);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetupDiSetDeviceRegistryPropertyW(IntPtr DeviceInfoSet, ref SP_DEVINFO_DATA DeviceInfoData, uint Property, byte[] PropertyBuffer, int PropertyBufferSize);

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern bool SetupDiCallClassInstaller(uint InstallFunction, IntPtr DeviceInfoSet, ref SP_DEVINFO_DATA DeviceInfoData);

        [DllImport("newdev.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool UpdateDriverForPlugAndPlayDevicesW(IntPtr hwndParent, string HardwareId, string FullInfPath, uint InstallFlags, out bool bRebootRequired);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr SetupDiGetClassDevsW(ref Guid ClassGuid, string Enumerator, IntPtr hwndParent, uint Flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern bool SetupDiEnumDeviceInfo(IntPtr DeviceInfoSet, uint MemberIndex, ref SP_DEVINFO_DATA DeviceInfoData);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetupDiGetDeviceRegistryPropertyW(IntPtr DeviceInfoSet, ref SP_DEVINFO_DATA DeviceInfoData, uint Property, out uint PropertyRegDataType, byte[] PropertyBuffer, int PropertyBufferSize, out int RequiredSize);

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern bool SetupDiDestroyDeviceInfoList(IntPtr DeviceInfoSet);
    }
}