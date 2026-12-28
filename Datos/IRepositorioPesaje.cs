#nullable enable
using Sap.Modelos;
using System;
using System.Collections.Generic;
using System.Text;

namespace Sap.Datos
{
    public interface IRepositorioPesaje
    {
        void GuardarPesaje(Pesaje pesaje);
        void ActualizarPesaje(Pesaje pesaje);
        List<Pesaje> ObtenerPendientes();
        int ContarPendientes();
        void RegistrarEvento(string usuario, string evento, string detalle);
        List<RegistroBitacora> ObtenerBitacora(string? filtroEvento = null, int limite = 500);
        List<Pesaje> ObtenerTodosLosPesajes(int limite = 500);
    }
}
