using System;
using System.IO;
using System.IO.Ports;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Collections.Generic;
using System.Windows.Threading;
using System.Diagnostics;

namespace KoreBridge
{
    public partial class MainWindow : Window
    {
        public SerialPort _entrada = new SerialPort();
        public SerialPort _salida1 = new SerialPort();
        public SerialPort _salida2 = new SerialPort();

        public MainWindow()
        {
            InitializeComponent();
            CargarPuertosDisponibles();

            // TIMER DE ESTADO: Solo verifica si el motor de fondo existe para informar al usuario.
            // NO inicia ninguna conexión de forma automática.
            DispatcherTimer statusCheckTimer = new DispatcherTimer();
            statusCheckTimer.Interval = TimeSpan.FromSeconds(2);
            statusCheckTimer.Tick += (s, e) => {
                statusCheckTimer.Stop();

                string rutaBat = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "MotorPuente.bat");

                if (File.Exists(rutaBat))
                {
                    Log("SYSTEM: Persistent Engine detected (Background).");
                    txtStatus.Text = "Status: Engine Running in Background";
                    txtStatus.Foreground = Brushes.DeepSkyBlue;
                }
                else
                {
                    Log("Status: System Ready. Manual deployment available.");
                    txtStatus.Text = "Status: Ready";
                    txtStatus.Foreground = Brushes.Gray;
                }
            };
            statusCheckTimer.Start();
        }

        private void CargarPuertosDisponibles()
        {
            string[] puertos = SerialPort.GetPortNames();
            List<string> listaSalida2 = puertos.ToList();
            listaSalida2.Insert(0, "--- NINGUNO ---");

            cbEntrada.ItemsSource = puertos;
            cbSalida.ItemsSource = puertos;
            cbSalida2.ItemsSource = listaSalida2;

            // Recuperar puertos guardados
            if (puertos.Contains(Properties.Settings.Default.PuertoIn))
                cbEntrada.SelectedItem = Properties.Settings.Default.PuertoIn;
            else if (puertos.Length > 0) cbEntrada.SelectedIndex = 0;

            if (puertos.Contains(Properties.Settings.Default.PuertoOut1))
                cbSalida.SelectedItem = Properties.Settings.Default.PuertoOut1;
            else if (puertos.Length > 1) cbSalida.SelectedIndex = 1;

            if (listaSalida2.Contains(Properties.Settings.Default.PuertoOut2))
                cbSalida2.SelectedItem = Properties.Settings.Default.PuertoOut2;
            else cbSalida2.SelectedIndex = 0;
        }

        // --- BOTÓN MANUAL PDF ---
        private void btnHelp_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string rutaManual = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Manual.pdf");
                if (File.Exists(rutaManual))
                {
                    Process.Start(new ProcessStartInfo(rutaManual) { UseShellExecute = true });
                    Log("Opening technical manual...");
                }
                else
                {
                    MessageBox.Show("Manual.pdf not found in the application folder.", "Help", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex) { Log("Manual error: " + ex.Message); }
        }

        // --- MOTOR PERSISTENTE: ARM BRIDGE ---
        private void btnInstalarMotor_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (cbEntrada.SelectedItem == null || cbSalida.SelectedItem == null) return;

                // Importante: Detener el puente de la interfaz para que el motor tenga los puertos libres
                DetenerPuente();

                string pIn = cbEntrada.SelectedItem.ToString();
                string pOut = cbSalida.SelectedItem.ToString();

                string rutaBat = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "MotorPuente.bat");
                string rutaStartup = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "KoreBridgeMotor.lnk");

                string contenidoBat = $@"@echo off
title MOTOR KOREBRIDGE - {pIn} a {pOut}
echo BRIDGE ACTIVE: {pIn} -> {pOut}. Close this to stop.
powershell -Command ""$pIn = new-Object System.IO.Ports.SerialPort {pIn},9600,None,8,One; $pOut = new-Object System.IO.Ports.SerialPort {pOut},9600,None,8,One; $pIn.Open(); $pOut.Open(); while($true) {{ if($pIn.BytesToRead -gt 0) {{ $d = $pIn.ReadExisting(); $pOut.Write($d); }} Start-Sleep -Milliseconds 50 }}""";

                File.WriteAllText(rutaBat, contenidoBat);

                Type t = Type.GetTypeFromProgID("WScript.Shell");
                dynamic shell = Activator.CreateInstance(t);
                var shortcut = shell.CreateShortcut(rutaStartup);
                shortcut.TargetPath = rutaBat;
                shortcut.WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory;
                shortcut.WindowStyle = 7; // Minimizado
                shortcut.Save();

                Log("⚡ ENGINE ARMED: Background persistence ready.");
                txtStatus.Text = "Status: Engine Armed";
                txtStatus.Foreground = Brushes.DeepSkyBlue;
                MessageBox.Show("System armed. The bridge will now run automatically on startup.");
            }
            catch (Exception ex) { MessageBox.Show("Deployment Error: " + ex.Message); }
        }

        // --- RESET ENGINE: Limpieza y Desactivación de persistencia ---
        private void btnLimpiarTodo_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                DetenerPuente();

                string rutaBat = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "MotorPuente.bat");
                string rutaStartup = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "KoreBridgeMotor.lnk");
                string rutaStartupVieja = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "KoreBridge.lnk");

                if (File.Exists(rutaBat)) File.Delete(rutaBat);
                if (File.Exists(rutaStartup)) File.Delete(rutaStartup);
                if (File.Exists(rutaStartupVieja)) File.Delete(rutaStartupVieja);

                // Matar cualquier motor de PowerShell activo
                var procesos = Process.GetProcessesByName("powershell");
                foreach (var p in procesos) { try { p.Kill(); } catch { } }

                Log("🛡️ ENGINE RESET: All persistence links removed.");
                txtStatus.Text = "Status: System Ready";
                txtStatus.Foreground = Brushes.Gray;
                MessageBox.Show("Persistence cleared and background processes stopped.");
            }
            catch (Exception ex) { Log("Reset error: " + ex.Message); }
        }

        // --- PUENTE DE INTERFAZ (MODO MANUAL) ---
        private void btnControl_Click(object sender, RoutedEventArgs e)
        {
            if (!_entrada.IsOpen)
            {
                try
                {
                    if (cbEntrada.SelectedItem == null || cbSalida.SelectedItem == null) return;

                    // Guardar configuración
                    Properties.Settings.Default.PuertoIn = cbEntrada.SelectedItem.ToString();
                    Properties.Settings.Default.PuertoOut1 = cbSalida.SelectedItem.ToString();
                    Properties.Settings.Default.PuertoOut2 = cbSalida2.SelectedItem.ToString();
                    Properties.Settings.Default.Save();

                    _entrada.PortName = cbEntrada.SelectedItem.ToString();
                    _entrada.BaudRate = 9600;
                    _entrada.DataReceived -= Puerto_DataReceived;
                    _entrada.DataReceived += Puerto_DataReceived;

                    _salida1.PortName = cbSalida.SelectedItem.ToString();
                    _salida1.BaudRate = 9600;

                    if (cbSalida2.SelectedItem.ToString() != "--- NINGUNO ---")
                    {
                        _salida2.PortName = cbSalida2.SelectedItem.ToString();
                        _salida2.BaudRate = 9600;
                        _salida2.Open();
                    }

                    _entrada.Open();
                    _salida1.Open();

                    btnControl.Content = "STOP INTERFACE BRIDGE";
                    btnControl.Background = new SolidColorBrush(Color.FromRgb(192, 57, 43));
                    Log($"GUI BRIDGE ACTIVE: {_entrada.PortName} -> {_salida1.PortName}");
                    txtStatus.Text = "Status: Interface Monitoring Active";
                }
                catch (Exception ex) { Log("Connection Error: " + ex.Message); DetenerPuente(); }
            }
            else { DetenerPuente(); }
        }

        private void Puerto_DataReceived(object sender, SerialDataReceivedEventArgs e)
        {
            try
            {
                string data = _entrada.ReadExisting();
                if (_salida1.IsOpen) _salida1.Write(data);
                if (_salida2.IsOpen) _salida2.Write(data);
                Dispatcher.Invoke(() => Log($"Data trace: {data.Trim()}"));
            }
            catch (Exception ex) { Dispatcher.Invoke(() => Log("Trace error: " + ex.Message)); }
        }

        private void DetenerPuente()
        {
            _entrada.DataReceived -= Puerto_DataReceived;
            if (_entrada.IsOpen) _entrada.Close();
            if (_salida1.IsOpen) _salida1.Close();
            if (_salida2.IsOpen) _salida2.Close();

            btnControl.Content = "DEPLOY INTERFACE";
            btnControl.Background = new SolidColorBrush(Color.FromRgb(16, 172, 132));
            Log("INTERFACE STOPPED.");
            txtStatus.Text = "Status: Ready";
            txtStatus.Foreground = Brushes.Gray;
        }

        private void Log(string m) { txtConsola.AppendText($"[{DateTime.Now:HH:mm:ss}] {m}\n"); txtConsola.ScrollToEnd(); }
    }
}