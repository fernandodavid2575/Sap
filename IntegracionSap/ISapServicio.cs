using System;
using System.Collections.Generic;
using System.Text;
using Sap.Modelos;
namespace Sap.IntegracionSap
{
    public interface ISapServicio
    {
        ResultadoSap EnviarPeso(Pesaje Pesaje);
    }
}
