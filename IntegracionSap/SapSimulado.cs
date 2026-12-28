using System;
using System.Collections.Generic;
using System.Text;
using Sap.Modelos;
using System.Threading;
namespace Sap.IntegracionSap
{
    public class SapSimulado : ISapServicio
    {
        private int _consecutivo = 1000;
        public bool SimularFallo { get; set; }
        public int DemoraMs { get; set; }

        public ResultadoSap EnviarPeso(Pesaje pesaje) 
        {
            if (DemoraMs > 0) {
                Thread.Sleep(DemoraMs);
            }
            if (SimularFallo) {
                return new ResultadoSap { Exitoso = false, Mensaje = "No se pudo conectar con Sap (simulacion)" };

            }
            _consecutivo++;
            return new ResultadoSap { Exitoso = true, NumeroDocumento = "sim_" + _consecutivo };
        }


    }
}
