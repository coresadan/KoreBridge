using System;
using System.IO.Ports;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Collections.Generic;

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
        }

        private void CargarPuertosDisponibles()
        {
            string? selIn = cbEntrada.SelectedItem?.ToString();
            string? selOut1 = cbSalida.SelectedItem?.ToString();
            string? selOut2 = cbSalida2.SelectedItem?.ToString();

            string[] puertos = SerialPort.GetPortNames();

            // Creamos una lista con una opción "NINGUNO" para la segunda salida
            List<string> listaConOpcionVacia = puertos.ToList();
            listaConOpcionVacia.Insert(0, "--- NINGUNO ---");

            cbEntrada.ItemsSource = puertos;
            cbSalida.ItemsSource = puertos;
            cbSalida2.ItemsSource = listaConOpcionVacia;

            // Restaurar selecciones
            if (selIn != null && puertos.Contains(selIn)) cbEntrada.SelectedItem = selIn;
            else if (puertos.Length > 0) cbEntrada.SelectedIndex = 0;

            if (selOut1 != null && puertos.Contains(selOut1)) cbSalida.SelectedItem = selOut1;
            else if (puertos.Length > 1) cbSalida.SelectedIndex = 1;

            if (selOut2 != null && listaConOpcionVacia.Contains(selOut2)) cbSalida2.SelectedItem = selOut2;
            else cbSalida2.SelectedIndex = 0; // Por defecto "NINGUNO"
        }

        private void btnControl_Click(object sender, RoutedEventArgs e)
        {
            if (!_entrada.IsOpen)
            {
                try
                {
                    if (cbEntrada.SelectedItem == null || cbSalida.SelectedItem == null) return;

                    // Entrada
                    _entrada.PortName = cbEntrada.SelectedItem.ToString();
                    _entrada.BaudRate = 9600;
                    _entrada.DataReceived -= Puerto_DataReceived;
                    _entrada.DataReceived += Puerto_DataReceived;

                    // Salida 1
                    _salida1.PortName = cbSalida.SelectedItem.ToString();
                    _salida1.BaudRate = 9600;

                    // Salida 2 (Solo si no es "NINGUNO")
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
                    MessageBox.Show("Error: " + ex.Message);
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
                string data = _entrada.ReadExisting();
                if (_salida1.IsOpen) _salida1.Write(data);
                if (_salida2.IsOpen) _salida2.Write(data);

                Dispatcher.Invoke(() => Log($"Dato: {data.Trim()}"));
            }
            catch (Exception ex) { Dispatcher.Invoke(() => Log("Error reenviando: " + ex.Message)); }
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