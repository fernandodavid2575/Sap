using System;
using System.Collections.Generic;
using System.Text;

namespace Sap.Modelos
{
    public class ResultadoSap
    {
        public bool Exitoso { get; set; }
        public bool ConfirmacionInvalida { get; set; }
        public string NumeroDocumento { get; set; } = "";
        public string Mensaje { get; set; } = "";

    }
}
