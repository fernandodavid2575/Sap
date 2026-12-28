#nullable enable
using Microsoft.Data.Sqlite;
using Sap.Balanza;
using Sap.Datos;
using Sap.IntegracionSap;
using Sap.Modelos;
using Sap.Servicios;
using Sap.Configuracion;
using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.IO.Ports;

namespace Sap
{
    public partial class Form1 : Form
    {
        private IlectorBalanza _lector;
        private ServicioPesaje _servicio = null!;
        private ConfiguracionBalanza _configBalanza = null!;
        private readonly Button _btnConfigurar = new Button();
        private readonly Button _btnHistorial = new Button();
        private readonly Label _lblPeso = new Label();
        private readonly Label _lblEstado = new Label();
        private readonly Label _lblMensaje = new Label();
        private readonly Button _btnLeer = new Button();
        private readonly Button _btnConfirmar = new Button();
        private readonly Button _btnEnviar = new Button();
        private readonly Button _btnReenviar = new Button();
        

        private int _pendientes;
        private bool _ocupado;

        public Form1()
        {
            InitializeComponent();

            _configBalanza = ConfiguracionBalanza.cargar();
            //_lector = new LectorBalanzaSimulado();
            //_lector.abrir();
            //var repo = new RepositorioSqlite();
            //_servicio = new ServicioPesaje(_lector, new SapSimulado(), repo);
            //_pendientes = _servicio.ContarPendientes();

            ConstruirPantalla();
            InicializarServicios();//Primero crea el servicio
            ActualizarBotones();// Despues actualiza los botones

            FormClosed += (s, e) => _lector?.cerrar();
        }

        private void InicializarServicios()
        {
            _lector?.cerrar();
            _lector = _configBalanza.UsarSimulador ? new LectorBalanzaSimulado() : new LectorBalanzaSerial(_configBalanza);

            var repo = new RepositorioSqlite();
            _servicio = new ServicioPesaje(_lector, new SapSimulado(), repo);
            _pendientes = _servicio.ContarPendientes();

            try
            {
                _lector.abrir();
                string origen = _configBalanza.UsarSimulador ? "Modo simulador de balanza activo" : $"Conectado  a {_configBalanza.PuertoCom} ({_configBalanza.BaudRate} bps)";
                MostrarMensaje(origen, Color.DimGray);
            }
            catch (Exception ex) 
            {
                MostrarMensaje($"No se pudo abrir {_configBalanza.PuertoCom}: {ex.Message}", Color.Firebrick);
            }
        }

        private void ConstruirPantalla()
        {
            Text = "Pesaje de balanza";
            // 520 , 340
            ClientSize = new Size(520, 445);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;

            _lblPeso.AutoSize = false;
            _lblPeso.SetBounds(20, 20, 480, 90);
            _lblPeso.BorderStyle = BorderStyle.FixedSingle;
            _lblPeso.Font = new Font("Segoe UI", 36F, FontStyle.Bold);
            _lblPeso.TextAlign = ContentAlignment.MiddleCenter;
            _lblPeso.Text = "-- --";

            _lblEstado.AutoSize = false;
            _lblEstado.SetBounds(20, 116, 480, 28);
            _lblEstado.Font = new Font("Segoe UI", 11F);
            _lblEstado.TextAlign = ContentAlignment.MiddleCenter;
            _lblEstado.ForeColor = Color.DimGray;
            _lblEstado.Text = "Sin Lectura";

            ConfigurarBoton(_btnLeer, "1. Leer peso", 20, BtnLeer_Click);
            ConfigurarBoton(_btnConfirmar, "2. Confirmar", 185, BtnConfirmar_Click);
            ConfigurarBoton(_btnEnviar, "3. Enviar a Sap", 350, BtnEnviar_Click);

            _lblMensaje.AutoSize = false;
            _lblMensaje.SetBounds(20, 236, 480, 90);
            _lblMensaje.Font = new Font("segoe UI", 11F);

            
            _btnLeer.Click += (s, e) => LeerPeso();

            //boton de reenvio
            _btnReenviar.Font = new Font("Sagoe UI", 10F, FontStyle.Bold);
            _btnReenviar.SetBounds(20, 330, 480, 45);
            _btnReenviar.Click += BtnReenviar_Click;
            Controls.Add(_btnReenviar);

            //boton de abrir el formconfiguracion
            _btnConfigurar.Text = "Configurar balanza(COM)";
            _btnConfigurar.Font = new Font("Segoe UI", 9.5F);
            //20 , 385, 480, 38
            _btnConfigurar.SetBounds(20, 385, 235, 38);
            _btnConfigurar.Click += BtnConfigurar_Click;

            //boton del HIstorial
            _btnHistorial.Text = "Historial";
            _btnHistorial.Font = new Font("Segoe UI", 9.5F);
            _btnHistorial.SetBounds(265, 385, 235, 38);
            _btnHistorial.Click += BtnHistorial_Click;

            Controls.Add(_lblPeso);
            Controls.Add(_lblEstado);
            Controls.Add(_lblMensaje);
            Controls.Add(_btnReenviar);
            Controls.Add(_btnConfigurar);
            Controls.Add(_btnHistorial);
        }



        //METODO AGREGADO PARA SIMULACION
        private void LeerPeso()
        {
            try
            {
                // Usamos tu lector simulado
                var lectura = _lector.LeerPeso();

                // Mostramos el valor y la unidad
                _lblPeso.Text = $"{lectura.Valor:F2} {lectura.Unidad}";

                // Mostramos estado
                _lblEstado.Text = lectura.EsEstable ? "Peso estable" : "Peso inestable";
            }
            catch (Exception ex)
            {
                _lblEstado.Text = "Error: " + ex.Message;
            }
        }




        private void ConfigurarBoton(Button boton, string texto, int x, EventHandler alHacerClic)
        { 
            boton.Text = texto;
            boton.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
            boton.SetBounds(x, 160, 150, 56);
            boton.Click += alHacerClic;
            Controls.Add(boton);
        }

        private void ActualizarBotones()
        {

            if (_servicio == null) 
            { 
            _btnLeer.Enabled = false;
            _btnConfirmar.Enabled = false;
            _btnEnviar.Enabled = false;
            _btnReenviar.Enabled = false;
            _btnConfigurar.Enabled = false;
            _btnHistorial.Enabled = false;
            return;
            }
            bool hayLecturaEstable = _servicio.LecturaActual != null && _servicio.LecturaActual.EsEstable;
            bool hayConfirmado = _servicio.PesajeConfirmado != null;

            _btnLeer.Enabled = !_ocupado;
            _btnConfirmar.Enabled = !_ocupado && hayLecturaEstable && !hayConfirmado;
            _btnEnviar.Enabled = !_ocupado && hayConfirmado;
            _btnReenviar.Enabled = !_ocupado && _pendientes > 0;
            _btnConfigurar.Enabled = !_ocupado;
            _btnHistorial.Enabled = !_ocupado;

            //boton reenviar
            _btnReenviar.Text = $"Reenviar pendientes ({_pendientes})";
            _btnReenviar.Enabled = !_ocupado && _pendientes > 0;
        }

        private void MostrarMensaje(string texto, Color color)
        { 
            _lblMensaje.ForeColor = color;
            _lblMensaje.Text = texto;
        }

        private async void BtnLeer_Click(object? sender, EventArgs e)
        {
            

        _ocupado = true;
            ActualizarBotones();
            MostrarMensaje("Leyendo la balanza ... ", Color.DimGray);

            try
            {
                LecturaPeso lectura = await _servicio.LeerPesoAsync(Environment.UserName);
                _lblPeso.Text = $"{lectura.Valor:f2}{lectura.Unidad}";
                if (lectura.EsEstable)
                {
                    _lblEstado.Text = "Peso estable. Comparalo con la balanza y confirma";
                    MostrarMensaje("", Color.DimGray);
                }
                else
                {
                    _lblEstado.Text = "Peso inestable";
                    MostrarMensaje("El peso no esta estable. Vuelve a leer", Color.DarkOrange);
                }
            }
            catch (Exception ex)
            {
                _lblPeso.Text = "-- --";
                _lblEstado.Text = "Sin lectura";
                MostrarMensaje("No se pudo leer la balanza: " + ex.Message, Color.Firebrick);
            }
            finally { 
            _ocupado = false;
                ActualizarBotones();
            }
        }

        private void BtnConfirmar_Click(object? sender, EventArgs e) {
            if (_servicio.Confirmar(Environment.UserName))
            {
                _lblEstado.Text = "Peso confirmado. Ya puedes enviarlo a SAP";
                MostrarMensaje("", Color.DimGray);
            }
            else {
                MostrarMensaje("No hay una lectura estable para confirmar", Color.Firebrick);
            }
            ActualizarBotones();
        }

        private async void BtnEnviar_Click(Object? sender, EventArgs e) {
            _ocupado = true;
            ActualizarBotones();
            MostrarMensaje("Enviado a Sap...", Color.DimGray);

            try
            {
                ResultadoSap resultado = await Task.Run(() => _servicio.EnviarSap());
                _pendientes = _servicio.ContarPendientes();

                if (resultado.ConfirmacionInvalida)
                {
                    if (_servicio.LecturaActual != null)
                    {
                        _lblPeso.Text = $"{_servicio.LecturaActual.Valor:F2}{_servicio.LecturaActual.Unidad}";
                    }
                    _lblEstado.Text = "Confirmacion anulada por cambio de peso";
                    MostrarMensaje(resultado.Mensaje, Color.Firebrick);
                    return;
                }
                if (resultado.Exitoso)
                {
                    MostrarMensaje("Enviado a SAP. Documento: " + resultado.NumeroDocumento, Color.DarkGreen);
                }
                else
                {
                    MostrarMensaje("SAP no respondió. Peso guardado en cola local: " + resultado.Mensaje, Color.DarkOrange);
                }
                _lblPeso.Text = "-- --";
                _lblEstado.Text = "Sin lectura";
            }
            catch (Exception ex)
            {
                MostrarMensaje("Error al enviar: " + ex.Message, Color.Firebrick);
            }
            finally { _ocupado = false;  ActualizarBotones(); }
        }

        private async void BtnReenviar_Click(object? sender, EventArgs e)
        {
            _ocupado = true;
            ActualizarBotones();
            MostrarMensaje("Reenviando pesajes pendientes a SAP ...", Color.DimGray);
            try
            {
                var (enviados, fallidos) = await Task.Run(() => _servicio.ReenviarPendiente());
                _pendientes = _servicio.ContarPendientes();

                Color color = fallidos == 0 ? Color.DarkGreen : Color.DarkOrange;
                MostrarMensaje($"Reenvío terminado. Enviados: {enviados}, aún pendientes: {fallidos}", color);
            }
            catch (Exception ex)
            {
                MostrarMensaje("Error al enviar pendientes: " + ex.Message, Color.Firebrick);
            }
            finally
            {
                _ocupado = false;
                ActualizarBotones();
            }
        }

        private void BtnConfigurar_Click(object? sender, EventArgs e) 
        {
            using var frm = new FormConfiguracion(_configBalanza);
            if (frm.ShowDialog(this) == DialogResult.OK) 
            {
                _lblPeso.Text = "-- --";
                _lblEstado.Text = "Sin lectura";
                InicializarServicios();
                ActualizarBotones();
            }
        }

        private void BtnHistorial_Click(object? sender, EventArgs e)
        {
            using var frm = new FormHistorial(_servicio);
            frm.ShowDialog(this);
        }
    }
}
