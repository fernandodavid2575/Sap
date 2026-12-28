using System;
using System.Collections.Generic;
using System.Text;
using Sap.Modelos;
namespace Sap.Balanza
{
    public class LectorBalanzaSimulado : IlectorBalanza
    {
        private readonly Random _azar = new Random();
        private decimal _pesoActual;
        public double ProbabilidadCambio { get; set; } = 0.05;
        public string Unidad { get; set; } = "kg";

        public void abrir() {
            _pesoActual = NuevoPeso();
        }

        public void cerrar() { 
        }

        public LecturaPeso LeerPeso() { 
        bool cambio = _azar.NextDouble() < ProbabilidadCambio;
        if(cambio || _pesoActual == 0m) {
                _pesoActual = NuevoPeso();
        }

            return new LecturaPeso
            {
                Valor = _pesoActual,
                Unidad = Unidad,
                EsEstable = !cambio,
                FechaHora = DateTime.Now
            };
    }


        private decimal NuevoPeso() {
            return Math.Round((decimal)(_azar.NextDouble() * 100.0) + 0.01m, 2);
        }
    }
}
