using System.IO.Ports;

namespace KoreBridge;

public class BridgeEngine
{
    private SerialPort _inputPort = new();
    private SerialPort _outputPort = new();

    // Evento para avisar a la ventana cuando llega un dato
    public event Action<string>? DataReceived;

    public void Start(string inputName, string outputName)
    {
        _inputPort.PortName = inputName;
        _inputPort.BaudRate = 9600;
        _inputPort.DataReceived += (s, e) => {
            string data = _inputPort.ReadExisting();

            // Reenvío automático al puerto virtual
            if (_outputPort.IsOpen) _outputPort.Write(data);

            // Avisamos a la interfaz
            DataReceived?.Invoke(data);
        };

        _outputPort.PortName = outputName;
        _outputPort.BaudRate = 9600;

        _inputPort.Open();
        _outputPort.Open();
    }

    public void Stop()
    {
        if (_inputPort.IsOpen) _inputPort.Close();
        if (_outputPort.IsOpen) _outputPort.Close();
    }
}