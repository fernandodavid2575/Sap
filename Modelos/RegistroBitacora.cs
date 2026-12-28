using System;
using System.Collections.Generic;
using System.Text;

namespace Sap.Modelos
{
    public class RegistroBitacora
    {
        public long Id { get; set; }
        public DateTime FechaHora { get; set; } 
        public string Usuario { get; set; } = "";
        public string Evento { get; set; } = "";
        public string Detalle { get; set; } = "";
    }
}
