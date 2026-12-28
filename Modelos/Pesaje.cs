using System;
using System.Collections.Generic;
using System.Text;

namespace Sap.Modelos
{
    public class Pesaje
    {
        public string IdUnico { get; set; } = Guid.NewGuid().ToString();
        public string Usuario { get; set; } = "";
        public decimal Peso { get; set; }
        public string Unidad { get; set; } = "kg";
        public DateTime FechaConfirmacion { get; set; } 
        public EstadoPesaje Estado { get; set; } = EstadoPesaje.Confirmado;
        public int Intentos { get; set; } 
        public string DocumentoSap { get; set; } = "";
        public string UltimoError { get; set; } = "";
    }
}
