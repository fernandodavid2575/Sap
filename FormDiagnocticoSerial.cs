#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Ports;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Sap;

public class FormDiagnosticoSerial : Form
{
    private const int SegundosPorPrueba = 3;
    private const int PasivoBarridoMs = 1500;
    private const int EsperaSondaMs = 500;

    private static readonly int[] BaudiosEstandar = { 9600, 4800, 2400, 1200, 19200 };
    private static readonly int[] BaudiosCompleto = { 9600, 4800, 2400, 1200, 19200, 38400, 57600, 115200 };

    private static readonly (int Bits, Parity Par, StopBits Stop, string Nombre)[] MarcosEstandar =
    {
        (8, Parity.None, StopBits.One, "8N1"),
        (7, Parity.Even, StopBits.One, "7E1"),
        (7, Parity.Odd, StopBits.One, "7O1"),
        (8, Parity.Even, StopBits.One, "8E1"),
    };

    private static readonly (int Bits, Parity Par, StopBits Stop, string Nombre)[] MarcosCompleto =
    {
        (8, Parity.None, StopBits.One, "8N1"),
        (7, Parity.Even, StopBits.One, "7E1"),
        (7, Parity.Odd, StopBits.One, "7O1"),
        (8, Parity.Even, StopBits.One, "8E1"),
        (7, Parity.None, StopBits.One, "7N1"),
        (8, Parity.Odd, StopBits.One, "8O1"),
        (8, Parity.None, StopBits.Two, "8N2"),
        (7, Parity.Even, StopBits.Two, "7E2"),
    };

    private static readonly (bool Dtr, bool Rts)[] LineasEstandar = { (true, true), (false, false) };
    private static readonly (bool Dtr, bool Rts)[] LineasCompleto =
        { (true, true), (false, false), (true, false), (false, true) };

    private sealed record Hallazgo(int Baud, int Bits, Parity Par, StopBits Stop, bool Dtr, bool Rts, int Bytes, double Legibles);

    private static readonly (int Baud, int Bits, Parity Par)[] CombinacionesAuto =
    {
        (9600, 8, Parity.None), (9600, 7, Parity.Even),
        (4800, 8, Parity.None), (4800, 7, Parity.Even),
        (2400, 8, Parity.None), (2400, 7, Parity.Even),
        (1200, 8, Parity.None), (1200, 7, Parity.Even),
        (19200, 8, Parity.None), (19200, 7, Parity.Even),
    };

    private SerialPort? _puerto;
    private CancellationTokenSource? _cts;
    private string _operacion = "";
    private volatile string _progreso = "";
    private StreamWriter? _captura;
    private string? _rutaCaptura;
    private bool _ocupado;
    private long _totalBytes;
    private readonly (int Baudios, int Bits, Parity Paridad, StopBits Parada) _inicial;

    private readonly ComboBox cmbPuerto = new() { DropDownStyle = ComboBoxStyle.DropDown, Width = 90 };
    private readonly ComboBox cmbBaudios = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 80 };
    private readonly ComboBox cmbBits = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 50 };
    private readonly ComboBox cmbParidad = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 80 };
    private readonly ComboBox cmbParada = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 110 };
    private readonly ComboBox cmbFlujo = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
    private readonly CheckBox chkDtr = new() { Text = "DTR", Checked = true, AutoSize = true };
    private readonly CheckBox chkRts = new() { Text = "RTS", Checked = true, AutoSize = true };
    private readonly TextBox txtComando = new() { Width = 120 };
    private readonly ComboBox cmbFin = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120 };
    private readonly CheckBox chkEnviarAuto = new() { Text = "Enviar el comando en cada prueba de la auto-detección", AutoSize = true };
    private readonly CheckBox chkHex = new() { Text = "Mostrar HEX", Checked = true, AutoSize = true };
    private readonly Button btnAbrir = Boton("Abrir puerto");
    private readonly Button btnEnviar = Boton("Enviar comando");
    private readonly Button btnAuto = Boton("Auto-detectar");
    private readonly Button btnUsar = Boton("Usar esta configuración");
    private readonly Button btnLimpiar = Boton("Limpiar");
    private readonly Button btnCopiar = Boton("Copiar resultado");
    private readonly Button btnGuardar = Boton("Guardar .txt");
    private readonly TextBox txtLog = new()
    {
        Multiline = true,
        ReadOnly = true,
        ScrollBars = ScrollBars.Vertical,
        Dock = DockStyle.Fill,
        Font = new Font("Consolas", 10F),
        BackColor = Color.White,
    };
    private readonly Label lblEstado = new() { AutoSize = true };
    private readonly ComboBox cmbAlcance = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 210 };
    private readonly TextBox txtSondas = new() { Width = 300, Text = @"SI|S|W|P|\x05" };
    private readonly CheckBox chkDetener = new() { Text = "Detener al encontrar texto legible", Checked = true, AutoSize = true };
    private readonly CheckBox chkCaptura = new() { Text = "Guardar captura en archivo (Documentos)", AutoSize = true };
    private readonly Button btnBarrido = Boton("Barrido completo");
    private readonly Button btnLoopback = Boton("Prueba de loopback");
    private readonly ToolTip _tip = new();

    public string Puerto => cmbPuerto.Text.Trim();
    public int Baudios => LeerEntero(cmbBaudios, 9600);
    public int BitsDatos => LeerEntero(cmbBits, 8);
    public Parity Paridad => cmbParidad.SelectedItem is Parity p ? p : Parity.None;
    public StopBits BitsParada => cmbParada.SelectedItem is StopBits s ? s : StopBits.One;
    public Handshake ControlFlujo => cmbFlujo.SelectedItem is Handshake h ? h : Handshake.None;
    public bool Dtr => chkDtr.Checked;
    public bool Rts => chkRts.Checked;

    public FormDiagnosticoSerial(string puerto = "COM1", int baudios = 9600, int bitsDatos = 8,
        Parity paridad = Parity.None, StopBits bitsParada = StopBits.One, string comando = "P")
    {
        Text = "Diagnóstico del puerto serial";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(960, 640);
        MinimumSize = new Size(800, 520);

        cmbBaudios.Items.AddRange(new object[] { "1200", "2400", "4800", "9600", "19200", "38400", "57600", "115200" });
        cmbBits.Items.AddRange(new object[] { "7", "8" });
        cmbParidad.Items.AddRange(new object[] { Parity.None, Parity.Even, Parity.Odd, Parity.Mark, Parity.Space });
        cmbParada.Items.AddRange(new object[] { StopBits.One, StopBits.Two, StopBits.OnePointFive });
        cmbFlujo.Items.AddRange(new object[]
        {
            Handshake.None, Handshake.XOnXOff, Handshake.RequestToSend, Handshake.RequestToSendXOnXOff
        });
        cmbFin.Items.AddRange(new object[] { "Ninguno", "CR  (\\r)", "LF  (\\n)", "CR+LF  (\\r\\n)" });

        cmbPuerto.Text = puerto;
        _inicial = (baudios, bitsDatos, paridad, bitsParada == StopBits.None ? StopBits.One : bitsParada);
        SeleccionarIniciales();
        txtComando.Text = comando;

        _tip.SetToolTip(txtComando, "Ejemplos:  P   |   W   |   \\x05  (byte de control en hexadecimal)");
        _tip.SetToolTip(chkDtr, "Muchas básculas y adaptadores USB-Serial no envían hasta que DTR está activo");
        _tip.SetToolTip(chkRts, "Se desactiva si el control de flujo usa RTS");

        cmbAlcance.Items.AddRange(new object[] { "Estándar (40 combinaciones)", "Completo (224 combinaciones)" });
        cmbAlcance.SelectedIndex = 0;
        _tip.SetToolTip(txtSondas, "Comandos que se envían en cada combinación, separados por |.\nSe les agrega el fin de línea elegido arriba. Déjalo vacío para solo escuchar.");
        _tip.SetToolTip(chkCaptura, "Guarda cada trama recibida (hora, texto y HEX) en un archivo de Documentos. Se aplica al abrir el puerto.");
        _tip.SetToolTip(btnLoopback, "Comprueba el adaptador USB-serial sin la báscula, uniendo los pines 2 y 3 del conector");
        _tip.SetToolTip(btnBarrido, "Prueba muchas combinaciones de baudios, bits, paridad y líneas DTR/RTS (varios minutos)");

        ConstruirPantalla();

        btnAbrir.Click += (_, _) => { if (_puerto?.IsOpen == true) Cerrar(); else Abrir(); };
        btnEnviar.Click += (_, _) => EnviarComando();
        btnAuto.Click += async (_, _) => await AutoDetectarAsync();
        btnBarrido.Click += async (_, _) => await BarridoAsync();
        btnLoopback.Click += async (_, _) => await LoopbackAsync();
        btnUsar.Click += (_, _) =>
        {
            if (Puerto.Length == 0) { Anotar("Escribe o elige un puerto antes de usar la configuración."); return; }
            DialogResult = DialogResult.OK;
        };
        btnLimpiar.Click += (_, _) => { txtLog.Clear(); _totalBytes = 0; ActualizarEstado(); };
        btnCopiar.Click += (_, _) => Copiar();
        btnGuardar.Click += (_, _) => Guardar();
        cmbPuerto.DropDown += (_, _) => CargarPuertos();
        cmbFlujo.SelectedIndexChanged += (_, _) => AplicarReglasFlujo();
        chkDtr.CheckedChanged += (_, _) => CambiarLinea("DTR", chkDtr.Checked);
        chkRts.CheckedChanged += (_, _) => CambiarLinea("RTS", chkRts.Checked);
        txtComando.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            EnviarComando();
        };

        AplicarReglasFlujo();
        ActualizarEstado();
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        CargarPuertos();
    }

    private static int LeerEntero(ComboBox combo, int porDefecto) =>
        int.TryParse(combo.SelectedItem as string ?? combo.Text, out int v) ? v : porDefecto;

    private bool SeleccionarIniciales()
    {
        bool cambio = false;
        string b = _inicial.Baudios.ToString();
        if (!cmbBaudios.Items.Contains(b)) cmbBaudios.Items.Add(b);

        void Elegir(ComboBox combo, object valor)
        {
            if (combo.SelectedIndex >= 0) return;
            combo.SelectedItem = valor;
            cambio = true;
        }

        Elegir(cmbBaudios, b);
        Elegir(cmbBits, _inicial.Bits == 7 ? "7" : "8");
        Elegir(cmbParidad, _inicial.Paridad);
        Elegir(cmbParada, _inicial.Parada);
        Elegir(cmbFlujo, Handshake.None);
        if (cmbFin.SelectedIndex < 0) { cmbFin.SelectedIndex = 3; cambio = true; }
        return cambio;
    }

    // ------------------------------------------------------------------ pantalla

    private void ConstruirPantalla()
    {
        var raiz = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, Padding = new Padding(10) };
        raiz.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        raiz.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        raiz.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        raiz.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        raiz.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        raiz.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        raiz.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var lineas = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        lineas.Controls.AddRange(new Control[] { chkDtr, chkRts });

        raiz.Controls.Add(Fila(
            Par("Puerto", cmbPuerto), Par("Baudios", cmbBaudios), Par("Bits de datos", cmbBits),
            Par("Paridad", cmbParidad), Par("Bits de parada", cmbParada),
            Par("Control de flujo (Handshake)", cmbFlujo), Par("Líneas de control", lineas)), 0, 0);

        raiz.Controls.Add(Fila(
            Par("Comando (opcional)", txtComando), Par("Fin de línea", cmbFin),
            Par(" ", btnEnviar), Par(" ", chkEnviarAuto), Par(" ", chkHex)), 0, 1);

        raiz.Controls.Add(Fila(
            Par("Alcance del barrido", cmbAlcance),
            Par("Comandos de prueba (separados por |)", txtSondas),
            Par(" ", chkDetener), Par(" ", chkCaptura)), 0, 2);

        raiz.Controls.Add(Fila(btnAbrir, btnAuto, btnBarrido, btnLoopback, btnUsar, btnLimpiar, btnCopiar, btnGuardar), 0, 3);
        raiz.Controls.Add(txtLog, 0, 4);
        raiz.Controls.Add(lblEstado, 0, 5);

        Controls.Add(raiz);
    }

    private static Button Boton(string texto) => new()
    {
        Text = texto,
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        Padding = new Padding(8, 2, 8, 2),
        Margin = new Padding(0, 0, 8, 6),
    };

    private static Control Par(string etiqueta, Control control)
    {
        var p = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Margin = new Padding(0, 0, 14, 4),
        };
        p.Controls.Add(new Label { Text = etiqueta, AutoSize = true, Margin = new Padding(0, 0, 0, 2) });
        control.Margin = new Padding(0);
        p.Controls.Add(control);
        return p;
    }

    private static FlowLayoutPanel Fila(params Control[] controles)
    {
        var f = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true };
        f.Controls.AddRange(controles);
        return f;
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (SeleccionarIniciales())
            Anotar("Aviso: había selectores sin valor; se aplicaron los valores iniciales.");
        Anotar($"Puertos que ve Windows: {PuertosVisibles()}");
        Anotar("Pasos: 1) pon un peso sobre la báscula  2) 'Abrir puerto' y mira si llegan datos  " +
               "3) si no llegan: 'Enviar comando', cambia DTR/RTS/flujo o usa 'Auto-detectar'.");
        Anotar("Si sale ACCESO DENEGADO, otro programa (HyperTerminal, otra ventana de la app) tiene el puerto abierto.");
        Anotar(new string('-', 90));
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _cts?.Cancel();
        Cerrar();
        base.OnFormClosing(e);
    }

    // ------------------------------------------------------------------ captura

    private void IniciarCaptura()
    {
        if (!chkCaptura.Checked) return;
        try
        {
            string carpeta = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            _rutaCaptura = Path.Combine(carpeta, $"captura-serial-{DateTime.Now:yyyyMMdd-HHmmss}.txt");
            _captura = new StreamWriter(_rutaCaptura, append: true, Encoding.UTF8) { AutoFlush = true };
            _captura.WriteLine($"# Captura iniciada {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            _captura.WriteLine($"# {Descripcion()}");
            Anotar($"Captura activada: {_rutaCaptura}");
        }
        catch (Exception ex)
        {
            Anotar($"No se pudo iniciar la captura: {ex.Message}");
            _captura = null;
            _rutaCaptura = null;
        }
    }

    private void CerrarCaptura()
    {
        if (_captura != null)
        {
            try { _captura.Dispose(); } catch { }
            _captura = null;
            if (_rutaCaptura != null) Anotar($"Captura guardada en {_rutaCaptura}");
        }
        _rutaCaptura = null;
    }

    private void EscribirCaptura(string linea)
    {
        try { _captura?.WriteLine(linea); } catch { }
    }

    // ------------------------------------------------------------------ puerto abierto

    private SerialPort CrearPuerto()
    {
        var sp = new SerialPort(Puerto, Baudios, Paridad, BitsDatos, BitsParada)
        {
            Handshake = ControlFlujo,
            DtrEnable = chkDtr.Checked,
            ReadTimeout = 500,
            WriteTimeout = 1000,
        };
        if (ControlFlujo is Handshake.None or Handshake.XOnXOff) sp.RtsEnable = chkRts.Checked;
        return sp;
    }

    private string Descripcion() =>
        $"{Puerto}, {Baudios} baudios, {BitsDatos} bits, paridad {Paridad}, parada {BitsParada}, " +
        $"flujo {ControlFlujo}, DTR {(Dtr ? "on" : "off")}, RTS {(Rts ? "on" : "off")}";

    private void Abrir()
    {
        if (Puerto.Length == 0) { Anotar("Escribe o elige un puerto (por ejemplo COM1)."); return; }

        SerialPort? sp = null;
        try
        {
            sp = CrearPuerto();
            sp.DataReceived += Puerto_DataReceived;
            sp.ErrorReceived += Puerto_ErrorReceived;
            sp.PinChanged += Puerto_PinChanged;
            sp.Open();
            sp.DiscardInBuffer();
            _puerto = sp;
            Anotar($"{Hora()}  PUERTO ABIERTO: {Descripcion()}");
            Anotar("   Esperando datos... (si la báscula solo responde a comando, usa 'Enviar comando')");
            Anotar($"   Líneas al abrir: {TextoLineas()}  (DSR=1 suele indicar un equipo encendido y conectado; " +
                   "muchos equipos no usan estas líneas, así que 0 no prueba nada)");
            IniciarCaptura();
            ActualizarEstado();
            _ = AvisarSiSinDatosAsync(sp);
        }
        catch (Exception ex)
        {
            if (sp != null)
            {
                sp.DataReceived -= Puerto_DataReceived;
                sp.ErrorReceived -= Puerto_ErrorReceived;
                sp.PinChanged -= Puerto_PinChanged;
                sp.Dispose();
            }
            Anotar($"{Hora()}  NO SE PUDO ABRIR {Puerto}: {Explicar(ex)}");
            ActualizarEstado();
        }
    }

    private void Cerrar()
    {
        var sp = _puerto;
        _puerto = null;
        if (sp == null) return;

        try
        {
            sp.DataReceived -= Puerto_DataReceived;
            sp.ErrorReceived -= Puerto_ErrorReceived;
            sp.PinChanged -= Puerto_PinChanged;
            if (sp.IsOpen) sp.Close();
        }
        catch { }
        finally { sp.Dispose(); }

        CerrarCaptura();
        Anotar($"{Hora()}  Puerto cerrado. Total recibido en esta sesión: {_totalBytes} bytes.");
        ActualizarEstado();
    }

    private async Task AvisarSiSinDatosAsync(SerialPort sp)
    {
        long inicio = _totalBytes;
        await Task.Delay(6000);
        if (!IsDisposed && ReferenceEquals(_puerto, sp) && _totalBytes == inicio)
        {
            Anotar($"{Hora()}  Pasaron 6 s sin datos. Si la báscula solo responde a comando usa 'Enviar comando'; " +
                   "si no, prueba DTR/RTS, otro puerto o 'Auto-detectar'.");
        }
    }

    private void Puerto_DataReceived(object sender, SerialDataReceivedEventArgs e)
    {
        try
        {
            var sp = (SerialPort)sender;
            int n = sp.BytesToRead;
            if (n <= 0) return;
            var buffer = new byte[n];
            int leidos = sp.Read(buffer, 0, n);
            if (leidos <= 0 || IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(new Action(() => MostrarRecibido(buffer, leidos))); }
            catch (InvalidOperationException) { }
            //catch (ObjectDisposedException) { }
        }
        catch (Exception) { }
    }

    private void Puerto_ErrorReceived(object sender, SerialErrorReceivedEventArgs e)
    {
        string pista = e.EventType is SerialError.Frame or SerialError.RXParity
            ? "  -> suele indicar baudios, bits de datos o paridad incorrectos"
            : "";
        Anotar($"{Hora()}  ERROR DE LINEA: {e.EventType}{pista}");
    }

    private void MostrarRecibido(byte[] datos, int n)
    {
        _totalBytes += n;
        int mostrar = Math.Min(n, 200);
        string sufijo = n > mostrar ? $" ... (+{n - mostrar} bytes)" : "";
        Anotar($"{Hora()}  {n} bytes  TEXTO: {AVisible(datos, mostrar)}{sufijo}");
        EscribirCaptura($"{Hora()}\t{n}\t{AVisible(datos, n)}\t{Hex(datos, n)}");
        if (chkHex.Checked)
        {
            string hexSufijo = n > mostrar ? $" ... (+{n - mostrar} bytes)" : "";
            Anotar($"                 HEX:   {Hex(datos, mostrar)}{hexSufijo}");
        }
        ActualizarEstado();
    }

    private void EnviarComando()
    {
        if (_puerto is not { IsOpen: true } sp)
        {
            Anotar("Abre el puerto antes de enviar un comando.");
            return;
        }

        try
        {
            var bytes = BytesComando();
            sp.Write(bytes, 0, bytes.Length);
            Anotar($"{Hora()}  >> ENVIADO {bytes.Length} bytes: {AVisible(bytes, bytes.Length)}");
        }
        catch (Exception ex)
        {
            Anotar($"{Hora()}  ERROR AL ENVIAR: {Explicar(ex)}");
        }
    }

    private byte[] BytesComando() => BytesDe(txtComando.Text);

    private byte[] BytesDe(string textoCrudo)
    {
        string texto = Regex.Replace(textoCrudo, @"\\x([0-9A-Fa-f]{2})",
            m => ((char)Convert.ToInt32(m.Groups[1].Value, 16)).ToString());
        string fin = cmbFin.SelectedIndex switch { 1 => "\r", 2 => "\n", 3 => "\r\n", _ => "" };
        string todo = texto + fin;
        var bytes = new byte[todo.Length];
        for (int i = 0; i < todo.Length; i++) bytes[i] = (byte)todo[i];
        return bytes;
    }

    private void CambiarLinea(string nombre, bool valor)
    {
        if (_puerto is not { IsOpen: true } sp) return;
        try
        {
            if (nombre == "DTR") sp.DtrEnable = valor; else sp.RtsEnable = valor;
            Anotar($"{Hora()}  {nombre} {(valor ? "activado" : "desactivado")} con el puerto abierto");
        }
        catch (Exception ex)
        {
            Anotar($"{Hora()}  No se pudo cambiar {nombre}: {ex.Message}");
        }
    }

    private void AplicarReglasFlujo() =>
        chkRts.Enabled = ControlFlujo is Handshake.None or Handshake.XOnXOff;

    // ------------------------------------------------------------------ auto-detección

    private async Task AutoDetectarAsync()
    {
        if (_ocupado && _operacion == "auto") { _cts?.Cancel(); return; }
        if (_ocupado) return;
        if (_puerto?.IsOpen == true) { Anotar("Cierra el puerto antes de auto-detectar."); return; }
        if (Puerto.Length == 0) { Anotar("Escribe o elige un puerto (por ejemplo COM1)."); return; }

        if (!SerialPort.GetPortNames().Contains(Puerto, StringComparer.OrdinalIgnoreCase))
        {
            Anotar($"El puerto {Puerto} no existe. Windows ve: {PuertosVisibles()}");
            return;
        }

        string puerto = Puerto;
        StopBits parada = BitsParada;
        Handshake flujo = ControlFlujo;
        bool dtr = Dtr, rts = Rts, enviar = chkEnviarAuto.Checked;
        byte[] cmd = BytesComando();

        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        _operacion = "auto";
        _progreso = "";
        _ocupado = true;
        ActualizarEstado();

        int maximo = CombinacionesAuto.Length * SegundosPorPrueba;
        Anotar($"--- Auto-detección en {puerto}: {CombinacionesAuto.Length} combinaciones de {SegundosPorPrueba} s " +
               $"(máx. {maximo} s). Deja un peso sobre la báscula. ---");
        try
        {
            var hallado = await Task.Run(() => Detectar(puerto, parada, flujo, dtr, rts, enviar, cmd, ct), ct);
            if (IsDisposed) return;

            if (hallado is { } h)
            {
                cmbBaudios.SelectedItem = h.Baud.ToString();
                cmbBits.SelectedItem = h.Bits.ToString();
                cmbParidad.SelectedItem = h.Par;
                Anotar("--- Configuración aplicada en los selectores. Pulsa 'Abrir puerto' para ver la lectura continua, " +
                       "o 'Usar esta configuración' para llevarla a la pantalla de configuración. ---");
                Anotar("Nota: la auto-detección usa los Bits de parada y Control de flujo actuales; " +
                       "si no funciona, pruébalos manualmente o usa 'Barrido completo'.");
            }
            else
            {
                Anotar("--- Ninguna combinación dio datos legibles. Prueba: otro puerto (COM4), marcar " +
                       "'Enviar el comando en cada prueba', cambiar DTR/RTS o el control de flujo, " +
                       "revisar el cable y que la báscula tenga activada la salida serial. ---");
            }
        }
        catch (OperationCanceledException) { Anotar("--- Detección cancelada ---"); }
        catch (Exception ex) { Anotar($"--- ERROR: {Explicar(ex)} ---"); }
        finally
        {
            _cts?.Dispose();
            _cts = null;
            _ocupado = false;
            _operacion = "";
            _progreso = "";
            if (!IsDisposed) ActualizarEstado();
        }
    }

    private (int Baud, int Bits, Parity Par)? Detectar(string puerto, StopBits parada, Handshake flujo,
        bool dtr, bool rts, bool enviar, byte[] cmd, CancellationToken ct)
    {
        foreach (var (baud, bits, par) in CombinacionesAuto)
        {
            ct.ThrowIfCancellationRequested();
            string titulo = $"{puerto}  {baud} baudios, {bits} bits, paridad {par}";
            var datos = new List<byte>();

            try
            {
                using var sp = new SerialPort(puerto, baud, par, bits, parada)
                {
                    Handshake = flujo,
                    DtrEnable = dtr,
                    WriteTimeout = 1000,
                };
                if (flujo is Handshake.None or Handshake.XOnXOff) sp.RtsEnable = rts;
                sp.Open();
                sp.DiscardInBuffer();
                if (enviar && cmd.Length > 0) sp.Write(cmd, 0, cmd.Length);

                var fin = DateTime.UtcNow.AddSeconds(SegundosPorPrueba);
                while (DateTime.UtcNow < fin && !ct.IsCancellationRequested)
                {
                    int n = sp.BytesToRead;
                    if (n > 0)
                    {
                        var tmp = new byte[n];
                        int r = sp.Read(tmp, 0, n);
                        datos.AddRange(tmp.Take(r));
                    }
                    else
                    {
                        ct.WaitHandle.WaitOne(50);
                    }
                }
            }
            catch (UnauthorizedAccessException) { throw; }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                Anotar($"{titulo} -> error: {ex.Message}");
                continue;
            }

            ct.ThrowIfCancellationRequested();

            if (datos.Count == 0)
            {
                Anotar($"{titulo} -> sin datos");
                continue;
            }

            var arr = datos.ToArray();
            double legibles = arr.Count(EsLegible) / (double)arr.Length;
            Anotar($"{titulo} -> {arr.Length} bytes ({legibles:P0} legibles)");
            Anotar($"   TEXTO: {AVisible(arr, Math.Min(arr.Length, 120))}");

            if (legibles >= 0.9)
            {
                Anotar($">>> FUNCIONA con {baud} baudios, {bits} bits, paridad {par}");
                return (baud, bits, par);
            }
            Anotar("   Llegan bytes pero ilegibles: baudios, bits o paridad no coinciden con la báscula.");
        }
        return null;
    }

    // ------------------------------------------------------------------ barrido completo

    private async Task BarridoAsync()
    {
        if (_ocupado && _operacion == "barrido") { _cts?.Cancel(); return; }
        if (_ocupado) return;
        if (_puerto?.IsOpen == true) { Anotar("Cierra el puerto antes del barrido."); return; }
        if (Puerto.Length == 0) { Anotar("Escribe o elige un puerto (por ejemplo COM1)."); return; }

        if (!SerialPort.GetPortNames().Contains(Puerto, StringComparer.OrdinalIgnoreCase))
        {
            Anotar($"El puerto {Puerto} no existe. Windows ve: {PuertosVisibles()}");
            return;
        }

        string puerto = Puerto;
        bool completo = cmbAlcance.SelectedIndex == 1;
        var baudios = completo ? BaudiosCompleto : BaudiosEstandar;
        var marcos = completo ? MarcosCompleto : MarcosEstandar;
        var lineas = completo ? LineasCompleto : LineasEstandar;
        Handshake flujo = ControlFlujo;
        bool detener = chkDetener.Checked;

        bool rtsControlado = flujo is Handshake.RequestToSend or Handshake.RequestToSendXOnXOff;
        if (rtsControlado) lineas = new[] { (true, true) };

        var sondasTexto = txtSondas.Text.Split('|', StringSplitOptions.RemoveEmptyEntries);
        var sondas = sondasTexto.Select(s => BytesDe(s.Trim())).ToArray();
        bool pasivo = sondas.Length == 0;
        int espera = pasivo ? PasivoBarridoMs : EsperaSondaMs;

        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        _operacion = "barrido";
        _progreso = "";
        _ocupado = true;
        ActualizarEstado();

        int total = baudios.Length * marcos.Length * lineas.Length;
        long tiempoTotal = (long)total * (pasivo ? PasivoBarridoMs : sondas.Length * EsperaSondaMs);
        Anotar($"--- Barrido completo en {puerto}: {total} combinaciones, " +
               (pasivo ? $"escucha pasiva de {PasivoBarridoMs} ms cada una" : $"{sondas.Length} sondas × {EsperaSondaMs} ms") +
               $" (aprox. {tiempoTotal / 1000} s, {tiempoTotal / 60000} min). Deja un peso sobre la báscula. ---");
        if (rtsControlado)
            Anotar("   Nota: el control de flujo usa RTS, así que las variantes de RTS no aplican (solo DTR).");

        try
        {
            var hallazgos = await Task.Run(() => EjecutarBarrido(
                puerto, baudios, marcos, lineas, flujo, sondas, espera, pasivo, detener, ct), ct);
            if (IsDisposed) return;
            MostrarHallazgos(hallazgos);
        }
        catch (OperationCanceledException) { Anotar("--- Barrido cancelado ---"); }
        catch (Exception ex) { Anotar($"--- ERROR: {Explicar(ex)} ---"); }
        finally
        {
            _cts?.Dispose();
            _cts = null;
            _ocupado = false;
            _operacion = "";
            _progreso = "";
            if (!IsDisposed) ActualizarEstado();
        }
    }

    private List<Hallazgo> EjecutarBarrido(string puerto, int[] baudios,
        (int Bits, Parity Par, StopBits Stop, string Nombre)[] marcos,
        (bool Dtr, bool Rts)[] lineas, Handshake flujo,
        byte[][] sondas, int esperaMs, bool pasivo, bool detener, CancellationToken ct)
    {
        var hallazgos = new List<Hallazgo>();
        int i = 0, total = baudios.Length * marcos.Length * lineas.Length;

        foreach (var baud in baudios)
            foreach (var marco in marcos)
                foreach (var linea in lineas)
                {
                    i++;
                    ct.ThrowIfCancellationRequested();

                    string prog = $"Barrido {i}/{total}: {baud} baudios, {marco.Nombre}, DTR={linea.Dtr} RTS={linea.Rts}";
                    _progreso = prog;
                    if (IsDisposed) return hallazgos;
                    try { BeginInvoke(new Action(ActualizarEstado)); } catch { }

                    var datos = new List<byte>();
                    try
                    {
                        using var sp = new SerialPort(puerto, baud, marco.Par, marco.Bits, marco.Stop)
                        {
                            Handshake = flujo,
                            DtrEnable = linea.Dtr,
                            ReadTimeout = 300,
                            WriteTimeout = 500,
                        };
                        if (flujo is Handshake.None or Handshake.XOnXOff) sp.RtsEnable = linea.Rts;

                        sp.Open();
                        sp.DiscardInBuffer();

                        if (pasivo)
                        {
                            var fin = DateTime.UtcNow.AddMilliseconds(esperaMs);
                            while (DateTime.UtcNow < fin && !ct.IsCancellationRequested)
                            {
                                int n = sp.BytesToRead;
                                if (n > 0)
                                {
                                    var tmp = new byte[n];
                                    int r = sp.Read(tmp, 0, n);
                                    datos.AddRange(tmp.Take(r));
                                }
                                else
                                {
                                    ct.WaitHandle.WaitOne(50);
                                }
                            }
                        }
                        else
                        {
                            foreach (var sonda in sondas)
                            {
                                if (ct.IsCancellationRequested) break;
                                sp.Write(sonda, 0, sonda.Length);
                                var fin = DateTime.UtcNow.AddMilliseconds(esperaMs);
                                while (DateTime.UtcNow < fin && !ct.IsCancellationRequested)
                                {
                                    int n = sp.BytesToRead;
                                    if (n > 0)
                                    {
                                        var tmp = new byte[n];
                                        int r = sp.Read(tmp, 0, n);
                                        datos.AddRange(tmp.Take(r));
                                    }
                                    else
                                    {
                                        ct.WaitHandle.WaitOne(20);
                                    }
                                }
                            }
                        }
                    }
                    catch (UnauthorizedAccessException) { throw; }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception) { continue; }

                    ct.ThrowIfCancellationRequested();
                    if (datos.Count == 0) continue;

                    var arr = datos.ToArray();
                    double legibles = arr.Count(EsLegible) / (double)arr.Length;

                    if (legibles >= 0.5 || arr.Length >= 10)
                    {
                        var h = new Hallazgo(baud, marco.Bits, marco.Par, marco.Stop, linea.Dtr, linea.Rts, arr.Length, legibles);
                        hallazgos.Add(h);
                        Anotar($"  {baud} {marco.Nombre} DTR={linea.Dtr} RTS={linea.Rts} -> {arr.Length} bytes ({legibles:P0} legibles)");
                        Anotar($"     TEXTO: {AVisible(arr, Math.Min(arr.Length, 80))}");

                        if (detener && legibles >= 0.9 && arr.Length >= 4)
                        {
                            Anotar($">>> Barrido detenido: {baud} {marco.Nombre} DTR={linea.Dtr} RTS={linea.Rts} da datos legibles");
                            return hallazgos;
                        }
                    }
                }
        return hallazgos;
    }

    private void MostrarHallazgos(List<Hallazgo> hallazgos)
    {
        if (hallazgos.Count == 0)
        {
            Anotar("--- Barrido terminado: ninguna combinación produjo datos. ---");
            Anotar("Revisa: puerto correcto, cable, báscula encendida con salida serial activada, " +
                   "y prueba 'Auto-detectar' o 'Prueba de loopback'.");
            return;
        }

        Anotar($"--- Barrido terminado: {hallazgos.Count} combinación(es) con datos. ---");
        Anotar("Mejores resultados (por % legible):");
        foreach (var h in hallazgos.OrderByDescending(x => x.Legibles).ThenByDescending(x => x.Bytes).Take(10))
        {
            Anotar($"  {h.Baud} baudios, {h.Bits}{NombreParidad(h.Par)}{NombreParada(h.Stop)} " +
                   $"DTR={h.Dtr} RTS={h.Rts} -> {h.Bytes} bytes, {h.Legibles:P0} legibles");
        }

        var mejor = hallazgos.OrderByDescending(x => x.Legibles).ThenByDescending(x => x.Bytes).First();
        if (mejor.Legibles >= 0.9)
        {
            cmbBaudios.SelectedItem = mejor.Baud.ToString();
            cmbBits.SelectedItem = mejor.Bits.ToString();
            cmbParidad.SelectedItem = mejor.Par;
            cmbParada.SelectedItem = mejor.Stop;
            chkDtr.Checked = mejor.Dtr;
            chkRts.Checked = mejor.Rts;
            Anotar($">>> Configuración aplicada: {mejor.Baud} baudios, " +
                   $"{mejor.Bits}{NombreParidad(mejor.Par)}{NombreParada(mejor.Stop)}, " +
                   $"DTR={mejor.Dtr} RTS={mejor.Rts}. Pulsa 'Abrir puerto' para ver la lectura continua.");
        }
        else
        {
            Anotar("Los mejores resultados tienen menos del 90% legible; prueba 'Auto-detectar' " +
                   "o revisa la configuración del equipo.");
        }
    }

    // ------------------------------------------------------------------ loopback

    private async Task LoopbackAsync()
    {
        if (_ocupado && _operacion == "loopback") { _cts?.Cancel(); return; }
        if (_ocupado) return;
        if (_puerto?.IsOpen == true) { Anotar("Cierra el puerto antes de la prueba de loopback."); return; }
        if (Puerto.Length == 0) { Anotar("Escribe o elige un puerto (por ejemplo COM1)."); return; }

        if (!SerialPort.GetPortNames().Contains(Puerto, StringComparer.OrdinalIgnoreCase))
        {
            Anotar($"El puerto {Puerto} no existe. Windows ve: {PuertosVisibles()}");
            return;
        }

        string puerto = Puerto;
        int baud = Baudios, bits = BitsDatos;
        Parity par = Paridad;
        StopBits stop = BitsParada;
        Handshake flujo = ControlFlujo;
        bool dtr = Dtr, rts = Rts;

        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        _operacion = "loopback";
        _progreso = "Loopback...";
        _ocupado = true;
        ActualizarEstado();

        Anotar("--- Prueba de loopback: une los pines 2 (RX) y 3 (TX) del conector, sin la báscula. ---");
        Anotar($"   Configuración: {puerto}, {baud} baudios, {bits} bits, paridad {par}, parada {stop}, flujo {flujo}");
        Anotar("   Se enviarán 10 bytes y se espera recibirlos de vuelta.");

        try
        {
            var ok = await Task.Run(() => EjecutarLoopback(puerto, baud, bits, par, stop, flujo, dtr, rts, ct), ct);
            if (IsDisposed) return;
            Anotar(ok
                ? ">>> LOOPBACK OK: el adaptador USB-serial funciona. El problema está en el cable o la báscula."
                : ">>> LOOPBACK FALLÓ: el adaptador no devuelve lo enviado. Verifica la unión 2-3, o prueba otra configuración.");
        }
        catch (OperationCanceledException) { Anotar("--- Loopback cancelado ---"); }
        catch (Exception ex) { Anotar($"--- ERROR: {Explicar(ex)} ---"); }
        finally
        {
            _cts?.Dispose();
            _cts = null;
            _ocupado = false;
            _operacion = "";
            _progreso = "";
            if (!IsDisposed) ActualizarEstado();
        }
    }

    private bool EjecutarLoopback(string puerto, int baud, int bits, Parity par, StopBits stop,
        Handshake flujo, bool dtr, bool rts, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        try
        {
            using var sp = new SerialPort(puerto, baud, par, bits, stop)
            {
                Handshake = flujo,
                DtrEnable = dtr,
                ReadTimeout = 500,
                WriteTimeout = 1000,
            };
            if (flujo is Handshake.None or Handshake.XOnXOff) sp.RtsEnable = rts;

            sp.Open();
            sp.DiscardInBuffer();
            sp.DiscardOutBuffer();

            var patron = new byte[] { 0x55, 0xAA, 0x01, 0x02, 0x03, 0x41, 0x42, 0x43, 0x7F, 0x80 };
            sp.Write(patron, 0, patron.Length);
            Anotar($"   Enviado: {Hex(patron, patron.Length)}");

            ct.WaitHandle.WaitOne(500);

            int n = sp.BytesToRead;
            if (n == 0)
            {
                Anotar("   Recibido: (nada)");
                return false;
            }

            var recibido = new byte[Math.Min(n, 256)];
            int r = sp.Read(recibido, 0, recibido.Length);
            Anotar($"   Recibido ({r} bytes): {Hex(recibido, r)}");

            int minLen = Math.Min(patron.Length, r);
            int coincidencias = 0;
            for (int i = 0; i < minLen; i++)
                if (patron[i] == recibido[i]) coincidencias++;

            double ratio = (double)coincidencias / patron.Length;
            Anotar($"   Coincidencias: {coincidencias}/{patron.Length} ({ratio:P0})");
            return ratio >= 0.9;
        }
        catch (UnauthorizedAccessException) { throw; }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            Anotar($"   Error en loopback: {ex.Message}");
            return false;
        }
    }

    // ------------------------------------------------------------------ utilidades

    private void CargarPuertos()
    {
        string actual = cmbPuerto.Text;
        cmbPuerto.Items.Clear();
        cmbPuerto.Items.AddRange(SerialPort.GetPortNames()
            .OrderBy(p => p.Length).ThenBy(p => p, StringComparer.OrdinalIgnoreCase)
            .Cast<object>().ToArray());
        cmbPuerto.Text = actual;
    }

    private void ActualizarEstado()
    {
        bool abierto = _puerto?.IsOpen == true;

        btnAbrir.Text = abierto ? "Cerrar puerto" : "Abrir puerto";
        btnAbrir.Enabled = !_ocupado;
        btnAuto.Text = _ocupado && _operacion == "auto" ? "Cancelar detección" : "Auto-detectar";
        btnAuto.Enabled = !abierto && (!_ocupado || _operacion == "auto");
        btnBarrido.Text = _ocupado && _operacion == "barrido" ? "Cancelar barrido" : "Barrido completo";
        btnBarrido.Enabled = !abierto && (!_ocupado || _operacion == "barrido");
        btnLoopback.Text = _ocupado && _operacion == "loopback" ? "Cancelar loopback" : "Prueba de loopback";
        btnLoopback.Enabled = !abierto && (!_ocupado || _operacion == "loopback");
        btnEnviar.Enabled = abierto;
        btnUsar.Enabled = !_ocupado;

        foreach (var c in new Control[] { cmbPuerto, cmbBaudios, cmbBits, cmbParidad, cmbParada, cmbFlujo })
            c.Enabled = !abierto && !_ocupado;

        lblEstado.Text = _ocupado
            ? (_progreso.Length > 0 ? _progreso : "Operación en curso...")
            : abierto
                ? $"Puerto abierto  |  {_totalBytes} bytes recibidos  |  {TextoLineas()}"
                : $"Puerto cerrado  |  {_totalBytes} bytes recibidos en total";
    }

    private void Anotar(string linea)
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            try { BeginInvoke(new Action<string>(Anotar), linea); }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException) { }
            return;
        }

        if (txtLog.TextLength > 250_000) txtLog.Text = txtLog.Text[^100_000..];
        txtLog.AppendText(linea + Environment.NewLine);
    }

    private void Copiar()
    {
        if (txtLog.TextLength == 0) return;
        try
        {
            Clipboard.SetText(txtLog.Text);
            Anotar("Resultado copiado al portapapeles.");
        }
        catch (Exception ex) { Anotar($"No se pudo copiar: {ex.Message}"); }
    }

    private void Guardar()
    {
        using var dlg = new SaveFileDialog
        {
            Filter = "Texto (*.txt)|*.txt",
            FileName = $"diagnostico-balanza-{DateTime.Now:yyyyMMdd-HHmm}.txt",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            File.WriteAllText(dlg.FileName, txtLog.Text, new UTF8Encoding(true));
            Anotar($"Guardado en {dlg.FileName}");
        }
        catch (Exception ex) { Anotar($"No se pudo guardar: {ex.Message}"); }
    }

    private static string Hora() => DateTime.Now.ToString("HH:mm:ss.fff");

    private static bool EsLegible(byte b) => b is 2 or 3 or 9 or 10 or 13 or (>= 32 and <= 126);

    private static string AVisible(byte[] d, int n)
    {
        var sb = new StringBuilder(n * 2);
        for (int i = 0; i < n; i++)
        {
            byte b = d[i];
            sb.Append(b switch
            {
                2 => "<STX>",
                3 => "<ETX>",
                9 => "<TAB>",
                10 => "<LF>",
                13 => "<CR>",
                >= 32 and <= 126 => ((char)b).ToString(),
                _ => $"<{b:X2}>",
            });
        }
        return sb.ToString();
    }

    private static string Hex(byte[] d, int n) => BitConverter.ToString(d, 0, n).Replace('-', ' ');

    private static string PuertosVisibles()
    {
        var p = SerialPort.GetPortNames();
        return p.Length == 0
            ? "(ninguno)"
            : string.Join(", ", p.OrderBy(x => x.Length).ThenBy(x => x, StringComparer.OrdinalIgnoreCase));
    }

    private static string NombreParidad(Parity p) => p switch
    {
        Parity.None => "N",
        Parity.Even => "E",
        Parity.Odd => "O",
        Parity.Mark => "M",
        Parity.Space => "S",
        _ => "?",
    };

    private static string NombreParada(StopBits s) => s switch
    {
        StopBits.One => "1",
        StopBits.Two => "2",
        StopBits.OnePointFive => "1.5",
        _ => "?",
    };

    private static string Explicar(Exception ex)
    {
        string causa = ex switch
        {
            UnauthorizedAccessException =>
                "ACCESO DENEGADO: otro programa (HyperTerminal, otra ventana de la app...) tiene abierto el puerto, o falta permiso",
            FileNotFoundException or DirectoryNotFoundException or ArgumentException =>
                $"el puerto no existe o su nombre no es válido (Windows ve: {PuertosVisibles()})",
            TimeoutException =>
                "tiempo de espera agotado al escribir (revisa el control de flujo)",
            IOException =>
                "error de E/S: ¿se desconectó el adaptador USB?",
            InvalidOperationException when ex.Message.Contains("abierto") =>
                "el puerto ya está abierto (ciérralo primero)",
            InvalidOperationException =>
                "operación no válida con el estado actual del puerto",
            _ => "error",
        };
        return $"{causa}  [{ex.GetType().Name}: {ex.Message}]";
    }

    private static string LineaSegura(Func<bool> leer)
    {
        try { return leer() ? "1" : "0"; }
        catch { return "?"; }
    }

    private string TextoLineas()
    {
        if (_puerto is not { IsOpen: true } sp) return "(puerto cerrado)";
        return $"CTS={LineaSegura(() => sp.CtsHolding)} " +
               $"DSR={LineaSegura(() => sp.DsrHolding)} " +
               $"CD={LineaSegura(() => sp.CDHolding)}";
    }

    private void Puerto_PinChanged(object sender, SerialPinChangedEventArgs e)
    {
        if (sender is not SerialPort sp) return;
        string lineas = $"CTS={LineaSegura(() => sp.CtsHolding)} " +
                        $"DSR={LineaSegura(() => sp.DsrHolding)} " +
                        $"CD={LineaSegura(() => sp.CDHolding)}";
        Anotar($"{Hora()}  LÍNEA CAMBIÓ: {e.EventType}  ->  {lineas}");
    }
}