using System;
using System.IO.Ports;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Collections.Generic;
using Microsoft.Win32; // Para el Registro de Windows
using System.Windows.Threading; // Para el Timer de auto-inicio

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

            // 1. Registrar para que inicie con Windows (puedes comentar esto si no lo quieres siempre)
            ConfigurarInicioAutomatico(true);

            // 2. AUTO-DEPLOY: Espera 2 segundos y activa el puente solo
            DispatcherTimer autoInicioTimer = new DispatcherTimer();
            autoInicioTimer.Interval = TimeSpan.FromSeconds(2);
            autoInicioTimer.Tick += (s, e) => {
                autoInicioTimer.Stop();
                if (!_entrada.IsOpen)
                {
                    Log("Iniciando Auto-Deploy de seguridad...");
                    btnControl_Click(null, null);
                }
            };
            autoInicioTimer.Start();
        }

        private void ConfigurarInicioAutomatico(bool activar)
        {
            try
            {
                RegistryKey rk = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", true);
                if (activar)
                    rk.SetValue("KoreBridge", System.Reflection.Assembly.GetExecutingAssembly().Location);
                else
                    rk.DeleteValue("KoreBridge", false);
            }
            catch { /* Silencioso si falla por permisos */ }
        }

        private void CargarPuertosDisponibles()
        {
            string[] puertos = SerialPort.GetPortNames();
            List<string> listaSalida2 = puertos.ToList();
            listaSalida2.Insert(0, "--- NINGUNO ---");

            cbEntrada.ItemsSource = puertos;
            cbSalida.ItemsSource = puertos;
            cbSalida2.ItemsSource = listaSalida2;

            // RECUPERAR MEMORIA: Intentamos poner lo que el usuario eligió la última vez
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

        private void btnControl_Click(object sender, RoutedEventArgs e)
        {
            if (!_entrada.IsOpen)
            {
                try
                {
                    if (cbEntrada.SelectedItem == null || cbSalida.SelectedItem == null) return;

                    // GUARDAR MEMORIA: Guardamos los puertos actuales para la próxima vez
                    Properties.Settings.Default.PuertoIn = cbEntrada.SelectedItem.ToString();
                    Properties.Settings.Default.PuertoOut1 = cbSalida.SelectedItem.ToString();
                    Properties.Settings.Default.PuertoOut2 = cbSalida2.SelectedItem.ToString();
                    Properties.Settings.Default.Save();

                    // Configurar Puertos
                    _entrada.PortName = cbEntrada.SelectedItem.ToString();
                    _entrada.BaudRate = 9600;
                    _entrada.DataReceived -= Puerto_DataReceived;
                    _entrada.DataReceived += Puerto_DataReceived;

                    _salida1.PortName = cbSalida.SelectedItem.ToString();
                    _salida1.BaudRate = 9600;

                    string? out2Name = cbSalida2.SelectedItem?.ToString();
                    bool usaSalida2 = out2Name != null && out2Name != "--- NINGUNO ---";

                    _entrada.Open();
                    _salida1.Open();

                    if (usaSalida2)
                    {
                        _salida2.PortName = out2Name;
                        _salida2.BaudRate = 9600;
                        _salida2.Open();
                    }

                    btnControl.Content = "STOP BRIDGE";
                    btnControl.Background = Brushes.DarkRed;
                    Log($"PUENTE ACTIVO: {_entrada.PortName} -> {_salida1.PortName}" + (usaSalida2 ? $" y {out2Name}" : ""));
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Error al conectar: " + ex.Message);
                    DetenerPuente();
                }
            }
            else
            {
                DetenerPuente();
            }
        }

        private void Puerto_DataReceived(object sender, SerialDataReceivedEventArgs e)
        {
            try
            {
                // Usamos ReadLine o ReadExisting dependiendo de tu pistola
                string data = _entrada.ReadExisting();

                // REPLICAR: Enviamos con WriteLine para forzar el "Enter" en los programas destino
                if (_salida1.IsOpen) _salida1.WriteLine(data);
                if (_salida2.IsOpen) _salida2.WriteLine(data);

                Dispatcher.Invoke(() => Log($"Dato enviado: {data.Trim()}"));
            }
            catch (Exception ex) { Dispatcher.Invoke(() => Log("Error: " + ex.Message)); }
        }

        private void DetenerPuente()
        {
            _entrada.DataReceived -= Puerto_DataReceived;
            if (_entrada.IsOpen) _entrada.Close();
            if (_salida1.IsOpen) _salida1.Close();
            if (_salida2.IsOpen) _salida2.Close();

            btnControl.Content = "DEPLOY BRIDGE";
            btnControl.Background = new SolidColorBrush(Color.FromRgb(16, 172, 132));
            Log("PUENTE DETENIDO.");
        }

        private void Log(string m) { txtConsola.AppendText($"[{DateTime.Now:HH:mm:ss}] {m}\n"); txtConsola.ScrollToEnd(); }
    }
}