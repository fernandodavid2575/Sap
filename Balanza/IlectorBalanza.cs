using Sap.Modelos;
using System;
using System.Collections.Generic;
using System.Text;
using System.IO.Ports;

namespace Sap.Balanza
{
    public interface IlectorBalanza
    {
        void abrir();
        void cerrar();
        LecturaPeso LeerPeso();
    }
}
