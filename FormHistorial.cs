using System;
using System.Collections.Generic;
using System.Text;
using System.Drawing;
using System.Windows.Forms;
using Sap.Servicios;
using System.IO;
using System.Globalization;

namespace Sap
{
    public class FormHistorial : Form
    {
        private readonly ServicioPesaje _servicio;
        private readonly ComboBox _cmbFiltro = new();
        private readonly DataGridView _dgvBitacora = new();
        private readonly DataGridView _dgvPesajes = new();
        private readonly TabControl _tabs = new();

        public FormHistorial(ServicioPesaje servicio) 
        { 
        _servicio = servicio;
            ConstruirPantalla();
            CargarDatos();
        }
        private void ConstruirPantalla() 
        {
            Text = "Historial y bitácora de pesajes";
            ClientSize = new Size(860, 520);
            MinimumSize = new Size(700, 420);
            StartPosition = FormStartPosition.CenterParent;

            
            _tabs.Dock = DockStyle.Fill;

            //remplazado
            //var tabs = new TabControl
            //{
            //    Dock = DockStyle.Fill
            //};


            //PESTAÑA 1, LECTURAS
            var tabBitacora = new TabPage("Bitácora (Lecturas y eventos)");
            var panelSuperior = new Panel
            {
                Dock = DockStyle.Top,
                Height = 44,
                Padding = new Padding(8)
            };

            var lblFiltro = new Label
            {
                Text = "Filtrar evento",
                AutoSize = true,
                Location = new Point(10, 14)
            };

            _cmbFiltro.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbFiltro.SetBounds(100, 10, 190, 26);
            _cmbFiltro.Items.AddRange(new object[]
                { 
                    "Todos",
                    "Lectura",
                    "Confirmacion",
                    "ConfirmacionInvalida",
                    "EnvioExitoso",
                    "EnvioFallido",
                    "ErrorBalanza"
                });
            _cmbFiltro.SelectedIndex = 0;
            _cmbFiltro.SelectedIndexChanged += (s, e) => CargarBitacora();

            var btnActualizar = new Button
            {
                Text = "Actualizar",
                Bounds = new Rectangle(305, 9, 100, 27)
            };
            btnActualizar.Click += (s, e) => CargarDatos();

            panelSuperior.Controls.Add(lblFiltro);
            panelSuperior.Controls.Add(_cmbFiltro);
            panelSuperior.Controls.Add(btnActualizar);

            ConfigurarTabla(_dgvBitacora);
            _dgvPesajes.DataBindingComplete += (s, e) => FormatearColumnasPesajes();
            tabBitacora.Controls.Add(_dgvBitacora);
            tabBitacora.Controls.Add(panelSuperior);

            //PESTAÑA 2, PESAJE CONFIRMADO Y ENVIADO
            var tabPesajes = new TabPage("Pesajes (SAP y Cola)");
            ConfigurarTabla(_dgvPesajes);
            tabPesajes.Controls.Add(_dgvPesajes);

            //solo tabs
            _tabs.TabPages.Add(tabBitacora);
            _tabs.TabPages.Add(tabPesajes);

            var panelInferior = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 175,
                Padding = new Padding(8)
            };
            var btnExportar = new Button
            {
                Text = "Exportar a CSV(Excel)",
                Width = 175,
                Dock = DockStyle.Right
            };
            btnExportar.Click += BtnExportar_Click;
            panelInferior.Controls.Add(btnExportar);

            Controls.Add(_tabs);
            Controls.Add(panelInferior);
        }

        private static void ConfigurarTabla(DataGridView dgv)
        { 
            dgv.Dock = DockStyle.Fill;
            dgv.ReadOnly = true;
            dgv.AllowUserToAddRows = false;
            dgv.AllowUserToDeleteRows = false;
            dgv.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgv.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgv.RowHeadersVisible = false;
            dgv.BackgroundColor = Color.White;
        }

        private void CargarDatos()
        {
            CargarBitacora();
            CargarPesajes();
        }

        private void CargarBitacora()
        {
            string? seleccion = _cmbFiltro.SelectedItem?.ToString();
            string? filtro = seleccion == "Todos" ? null : seleccion;

            _dgvBitacora.DataSource = _servicio.ObtenerBitacora(filtro);

            if (_dgvBitacora.Columns["Id"] != null)
            {
                _dgvBitacora.Columns["Id"]!.FillWeight = 25;
            }
            if (_dgvBitacora.Columns["FechaHora"] != null)
            {
                _dgvBitacora.Columns["FechaHora"]!.HeaderText = "Fecha y hora";
                _dgvBitacora.Columns["FechaHora"]!.DefaultCellStyle.Format = "dd/MM/yyyy HH:mm:ss";
                _dgvBitacora.Columns["FechaHora"]!.FillWeight = 70;
            }
            if (_dgvBitacora.Columns["Usuario"] != null)
            {
                _dgvBitacora.Columns["Usuario"]!.FillWeight = 55;
            }
            if (_dgvBitacora.Columns["Evento"] != null)
            {
                _dgvBitacora.Columns["Evento"]!.FillWeight = 65;
            }
            if (_dgvBitacora.Columns["Detalle"] != null) 
            {
                _dgvBitacora.Columns["Detalle"]!.FillWeight = 160;
            }
        }

        private void CargarPesajes() 
        {
            _dgvPesajes.DataSource = _servicio.ObtenerHistorialPesajes();
            FormatearColumnasPesajes();
        }

        private void FormatearColumnasPesajes()
        {
            if (_dgvPesajes.Columns["FechaConfirmacion"] is DataGridViewColumn colFecha)
            {
                colFecha.HeaderText = "Fecha";
                colFecha.DefaultCellStyle.Format = "dd/MM/yyyy HH:mm:ss";
            }
            if (_dgvPesajes.Columns["DocumentoSap"] is DataGridViewColumn colDoc)
            {
                colDoc.HeaderText = "Doc. SAP";
            }
            if (_dgvPesajes.Columns["UltimoError"] is DataGridViewColumn colError)
            {
                colError.HeaderText = "Último error";
            }
            if (_dgvPesajes.Columns["IdUnico"] is DataGridViewColumn colId)
            {
                colId.HeaderText = "ID Único";
            }
        }

        //EXPORTAR A EXCEL
        private void BtnExportar_Click(object? sender, EventArgs e)
        {
            bool esBitacora = _tabs.SelectedIndex == 0;
            DataGridView tabla = esBitacora ? _dgvBitacora : _dgvPesajes;
            string prefijo = esBitacora ? "Bitacora" : "Pesajes";

            if (tabla.Rows.Count == 0) 
            {
                MessageBox.Show(
                    "No hay registros para exportar en la pestaña actual",
                    "Exportar",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }
            using var dialogo = new SaveFileDialog
            {
                Title = "Guardar historial en CSV",
                Filter = "Archivo CSV para Excel (*.csv|*.csv)",
                FileName = $"{prefijo}_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
            };

            if (dialogo.ShowDialog(this) != DialogResult.OK) 
            {
                return;
            }
            try
            {
                ExportarTablaACsv(tabla, dialogo.FileName);
                MessageBox.Show(
                    "Archivo exportado correctamente: \n + diagolo.FileName",
                    "Exportar",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "No se pudo guardar el archivo (verifica que no esté abierto Excel): \n" + ex.Message,
                    "Error al exportar",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private static void ExportarTablaACsv(DataGridView tabla, string rutaArchivo)
        {
            string separador = CultureInfo.CurrentCulture.TextInfo.ListSeparator;
            if (string.IsNullOrEmpty(separador)) 
            {
                separador = ",";
            }
            var columnasVisibles = new System.Collections.Generic.List<DataGridViewColumn>();
            foreach(DataGridViewColumn col in tabla.Columns)
            {
                if (col.Visible)
                { 
                    columnasVisibles.Add(col);
                }
            }
            using var escritor = new StreamWriter(rutaArchivo, false, new UTF8Encoding(true));

            var encabezados = new string[columnasVisibles.Count];
            for (int i = 0; i < columnasVisibles.Count; i++) 
            {
                encabezados[i] = EscaparCsv(columnasVisibles[i].HeaderText, separador);
            }
            escritor.WriteLine(string.Join(separador, encabezados));

            foreach (DataGridViewRow fila in tabla.Rows) 
            {
                if (fila.IsNewRow) 
                {
                    continue;
                }
                var valores = new string[columnasVisibles.Count];
                for (int i = 0; i < columnasVisibles.Count; i++) 
                { 
                    string texto = fila.Cells[columnasVisibles[i].Index].FormattedValue?.ToString() ?? "";
                    valores[i] = EscaparCsv(texto, separador);
                }
                escritor.WriteLine(string.Join(separador, valores));
            }
        }
        private static string EscaparCsv(string valor, string separador      
            
            )
        {
            bool requiereComillas = valor.Contains(separador)
                    || valor.Contains('"')
                    || valor.Contains('\n')
                    || valor.Contains("\r");

            return requiereComillas
                ? "\"" + valor.Replace("\"", "\"\"") + "\""
                : valor;
        }
    }
}
