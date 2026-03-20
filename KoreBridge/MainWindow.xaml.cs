using System;
using System.IO;
using System.IO.Ports;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Collections.Generic;
using Microsoft.Win32;
using System.Windows.Threading;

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

            // Auto-Deploy inicial para la interfaz (2 segundos de espera)
            DispatcherTimer autoInicioTimer = new DispatcherTimer();
            autoInicioTimer.Interval = TimeSpan.FromSeconds(2);
            autoInicioTimer.Tick += (s, e) => {
                autoInicioTimer.Stop();
                if (!_entrada.IsOpen)
                {
                    Log("Iniciando Auto-Deploy de interfaz...");
                    btnControl_Click(null, null);
                }
            };
            autoInicioTimer.Start();
        }

        private void CargarPuertosDisponibles()
        {
            string[] puertos = SerialPort.GetPortNames();
            List<string> listaSalida2 = puertos.ToList();
            listaSalida2.Insert(0, "--- NINGUNO ---");

            cbEntrada.ItemsSource = puertos;
            cbSalida.ItemsSource = puertos;
            cbSalida2.ItemsSource = listaSalida2;

            // Recuperar memoria de puertos seleccionados anteriormente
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

        // --- MOTOR PERSISTENTE: GENERAR BAT Y ACCESO DIRECTO ---
        private void btnInstalarMotor_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (cbEntrada.SelectedItem == null || cbSalida.SelectedItem == null) return;

                string pIn = cbEntrada.SelectedItem.ToString();
                string pOut = cbSalida.SelectedItem.ToString();

                string rutaBat = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "MotorPuente.bat");
                string rutaStartup = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "KoreBridgeMotor.lnk");

                // El script de PowerShell lee byte a byte y lo envía al destino
                string contenidoBat = $@"@echo off
title MOTOR KOREBRIDGE - {pIn} a {pOut}
echo Puente ACTIVO entre {pIn} y {pOut}. No cierres esta ventana.
powershell -Command ""$pIn = new-Object System.IO.Ports.SerialPort {pIn},9600,None,8,One; $pOut = new-Object System.IO.Ports.SerialPort {pOut},9600,None,8,One; $pIn.Open(); $pOut.Open(); while($true) {{ if($pIn.BytesToRead -gt 0) {{ $d = $pIn.ReadExisting(); $pOut.Write($d); }} Start-Sleep -Milliseconds 50 }}""";

                File.WriteAllText(rutaBat, contenidoBat);

                // Crear Acceso Directo mediante WScript dinámico
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                dynamic shell = Activator.CreateInstance(t);
                var shortcut = shell.CreateShortcut(rutaStartup);
                shortcut.TargetPath = rutaBat;
                shortcut.WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory;
                shortcut.WindowStyle = 7; // Minimizado
                shortcut.Save();

                Log("⚡ MOTOR INSTALADO: El puente arrancará solo con Windows.");
                MessageBox.Show("Puente blindado con éxito. Ahora el sistema es autónomo.");
            }
            catch (Exception ex) { MessageBox.Show("Error al blindar: " + ex.Message); }
        }

        // --- DETENER TODO Y LIMPIAR EL INICIO DE WINDOWS ---
        private void btnLimpiarTodo_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                DetenerPuente();
                string rutaStartup = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "KoreBridgeMotor.lnk");
                if (File.Exists(rutaStartup)) File.Delete(rutaStartup);

                var procesos = System.Diagnostics.Process.GetProcessesByName("powershell");
                foreach (var p in procesos) p.Kill();

                Log("🛡️ SISTEMA LIMPIO: Se ha eliminado el arranque automático.");
                MessageBox.Show("Arranque automático desactivado.");
            }
            catch (Exception ex) { Log("Error limpieza: " + ex.Message); }
        }

        // --- PUENTE DE INTERFAZ (MANUAL) ---
        private void btnControl_Click(object sender, RoutedEventArgs e)
        {
            if (!_entrada.IsOpen)
            {
                try
                {
                    if (cbEntrada.SelectedItem == null || cbSalida.SelectedItem == null) return;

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

                    _entrada.Open();
                    _salida1.Open();

                    btnControl.Content = "STOP INTERFACE BRIDGE";
                    btnControl.Background = new SolidColorBrush(Color.FromRgb(192, 57, 43));
                    Log($"PUENTE ACTIVO (GUI): {_entrada.PortName} -> {_salida1.PortName}");
                }
                catch (Exception ex) { Log("Error: " + ex.Message); DetenerPuente(); }
            }
            else { DetenerPuente(); }
        }

        private void Puerto_DataReceived(object sender, SerialDataReceivedEventArgs e)
        {
            try
            {
                string data = _entrada.ReadExisting();
                if (_salida1.IsOpen) _salida1.Write(data);
                if (_salida2.IsOpen && _salida2.PortName != "--- NINGUNO ---") _salida2.Write(data);
                Dispatcher.Invoke(() => Log($"Dato replicado: {data.Trim()}"));
            }
            catch (Exception ex) { Dispatcher.Invoke(() => Log("Error Datos: " + ex.Message)); }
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
        }

        private void Log(string m) { txtConsola.AppendText($"[{DateTime.Now:HH:mm:ss}] {m}\n"); txtConsola.ScrollToEnd(); }
    }
}