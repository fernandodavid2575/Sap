using System;
using System.Collections.Generic;
using System.Text;
using System.Drawing;
using System.IO.Ports;
using System.Windows.Forms;
using Sap.Balanza;
using Sap.Modelos;
using Sap.Configuracion;

namespace Sap
{
    public class FormConfiguracion : Form
    {
        private readonly ConfiguracionBalanza _config;

        private readonly CheckBox _chkSimulador = new();
        private readonly CheckBox _chkContinuo = new();
        private readonly ComboBox _cmbPuerto = new();
        private readonly ComboBox _cmbBaudRate = new();
        private readonly ComboBox _cmbParidad = new();
        private readonly ComboBox _cmbBitsParada = new();
        private readonly TextBox _textComando = new();
        private readonly Label _lblPrueba = new();



        public FormConfiguracion(ConfiguracionBalanza config)
        {
            _config = config;
            ConstruirPantalla();
            CargarValores();
        }

        private void ConstruirPantalla()
        {
            Text = "Configuracion de balanza (COM)";
            ClientSize = new Size(420, 390);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;

            _chkSimulador.Text = "Usar balanza simulada (modo pruebas)";
            _chkSimulador.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            _chkSimulador.SetBounds(20, 15, 370, 26);
            _chkSimulador.CheckedChanged += (s, e) => ActualizarCamposHabilitados();
            Controls.Add(_chkSimulador);

            AgregarFila("Puerto COM: ", _cmbPuerto, 55);
            _cmbPuerto.DropDownStyle = ComboBoxStyle.DropDown;
            _cmbPuerto.Items.AddRange(SerialPort.GetPortNames());

            AgregarFila("Baudios (BaudRate): ", _cmbBaudRate, 92);
            _cmbBaudRate.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbBaudRate.Items.AddRange(new object[] { 2400, 4800, 9600, 19200, 38400, 57600, 115200 });

            AgregarFila("Paridad: ", _cmbParidad, 129);
            _cmbParidad.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbParidad.DataSource = Enum.GetValues(typeof(Parity));

            AgregarFila("Bits de parada: ", _cmbBitsParada, 166);
            _cmbBitsParada.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbBitsParada.DataSource = Enum.GetValues(typeof(StopBits));

            _chkContinuo.Text = "Transmision continua(desmarcar requiere comando)";
            _chkContinuo.SetBounds(20, 205, 380, 24);
            _chkContinuo.CheckedChanged += (s, e) => _textComando.Enabled = !_chkSimulador.Checked && !_chkContinuo.Checked;
            Controls.Add(_chkContinuo);

            AgregarFila("Comando solicitud: ", _textComando, 238);

            var btnProbar = new Button { Text = "Probar puerto", Bounds = new Rectangle(20, 280, 130, 36) };
            btnProbar.Click += BtnProbar_Click;
            Controls.Add(btnProbar);

            _lblPrueba.SetBounds(160, 280, 240, 45);
            _lblPrueba.ForeColor = Color.DimGray;
            Controls.Add(_lblPrueba);

            var btnGuardar = new Button { Text = "Guardar", Bounds = new Rectangle(210, 338, 90, 36) };
            btnGuardar.Click += BtnGuardar_Click;
            Controls.Add(btnGuardar);

            var btnCancelar = new Button { Text = "Cancelar", Bounds = new Rectangle(310, 338, 90, 36) };
            btnCancelar.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(btnCancelar);

            // PARA BTN DIAGNOSTICO
            var btnDiagnostico = new Button
            {
                Text = "Diágnostico COM",
                Width = 130,
                Height = 30,
            };

            btnDiagnostico.Click += (_, _) =>
            {
                using var frm = new FormDiagnocticoSerial();
                frm.ShowDialog(this);
            };
            Controls.Add(btnDiagnostico);
        }

        private void AgregarFila(string etiqueta, Control control, int y)
        {
            var lbl = new Label { Text = etiqueta, Bounds = new Rectangle(20, y + 4, 150, 22) };
            control.SetBounds(180, y, 220, 26);
            Controls.Add(lbl);
            Controls.Add(control);
        }

        private void CargarValores()
        {
            _chkSimulador.Checked = _config.UsarSimulador;
            _cmbPuerto.Text = _config.PuertoCom;
            _cmbBaudRate.SelectedItem = _config.BaudRate;
            _cmbParidad.SelectedItem = _config.Paridad;
            _cmbBitsParada.SelectedItem = _config.BitsParada;
            _chkContinuo.Checked = _config.ModoContinuo;
            _textComando.Text = _config.ComandoSolicitud;
            ActualizarCamposHabilitados();
        }

        private void ActualizarCamposHabilitados()
        {
            bool real = !_chkSimulador.Checked;
            _cmbPuerto.Enabled = real;
            _cmbBaudRate.Enabled = real;
            _cmbParidad.Enabled = real;
            _cmbBitsParada.Enabled = real;
            _chkContinuo.Enabled = real;
            _textComando.Enabled = real && !_chkContinuo.Checked;
        }

        private ConfiguracionBalanza ConstruirDesdeFormulario() => new()
        {
            UsarSimulador = _chkSimulador.Checked,
            PuertoCom = _cmbPuerto.Text.Trim(),
            BaudRate = (int)(_cmbBaudRate.SelectedItem ?? 9600),
            Paridad = (Parity)(_cmbParidad.SelectedItem ?? Parity.None),
            BitsParada = (StopBits)(_cmbBitsParada.SelectedItem ?? StopBits.One),
            ModoContinuo = _chkContinuo.Checked,
            ComandoSolicitud = _textComando.Text.Trim()
        };

        private void BtnProbar_Click(object? sender, EventArgs e)
        {
            ConfiguracionBalanza prueba = ConstruirDesdeFormulario();
            IlectorBalanza lector = prueba.UsarSimulador ? new LectorBalanzaSimulado() : new LectorBalanzaSerial(prueba);
            try
            {
                lector.abrir();
                LecturaPeso lectura = lector.LeerPeso();
                _lblPrueba.ForeColor = Color.DarkGreen;
                _lblPrueba.Text = $"OK: {lectura.Valor:F2}{lectura.Unidad}(Estable: {lectura.EsEstable})";
            }
            catch (Exception ex)
            {
                _lblPrueba.ForeColor = Color.Firebrick;
                _lblPrueba.Text = ex.Message;
            }
            finally
            {
                lector.cerrar();
            }
        }

        private void BtnGuardar_Click(object? sender, EventArgs e)
        {
            ConfiguracionBalanza nueva = ConstruirDesdeFormulario();
            _config.UsarSimulador = nueva.UsarSimulador;
            _config.PuertoCom = nueva.PuertoCom;
            _config.BaudRate = nueva.BaudRate;
            _config.Paridad = nueva.Paridad;
            _config.BitsParada = nueva.BitsParada;
            _config.ModoContinuo = nueva.ModoContinuo;
            _config.ComandoSolicitud = nueva.ComandoSolicitud;
            _config.Guardar();

            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
