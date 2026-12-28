using System;
using System.Collections.Generic;
using System.Text;

namespace Sap.Modelos
{
    public class LecturaPeso
    {
        public decimal Valor { get; set; }
        public string Unidad { get; set; } = "kg";
        public bool EsEstable { get; set; }
        public DateTime FechaHora { get; set; } = DateTime.Now;
    }
}
