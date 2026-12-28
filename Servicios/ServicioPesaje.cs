using System;
using System.Collections.Generic;
using System.Text;
using System.Linq;
using System.Threading;
using Sap.Balanza;
using Sap.IntegracionSap;
using Sap.Modelos;
using Sap.Datos;
using System.Linq.Expressions;

namespace Sap.Servicios
{
    public class ServicioPesaje
    {
        private const int LecturaParaEstabilidad = 3;
        private const int PausaEntreLecturasMs = 300;
        private readonly IlectorBalanza _lector;
        private readonly ISapServicio _sap;
        private readonly IRepositorioPesaje _repo;
        public LecturaPeso? LecturaActual { get; private set; }
        public Pesaje? PesajeConfirmado { get; private set; }

        public ServicioPesaje(IlectorBalanza lector, ISapServicio sap, IRepositorioPesaje repo)
        {
            _lector = lector;
            _sap = sap;
            _repo = repo;
        }

        public async Task<LecturaPeso> LeerPesoAsync(string usuario)
        {
            PesajeConfirmado = null;
            LecturaActual = null;

            try
            {
                var lecturas = new List<LecturaPeso>();
                for (int i = 0; i < LecturaParaEstabilidad; i++)
                {
                    if (i > 0)
                    {
                        await Task.Delay(PausaEntreLecturasMs);
                    }
                    lecturas.Add(_lector.LeerPeso());
                }

                bool estable = lecturas.All(l => l.EsEstable && l.Valor == lecturas.First().Valor);

                LecturaPeso ultima = lecturas[lecturas.Count - 1];
                LecturaActual = new LecturaPeso
                {
                    Valor = ultima.Valor,
                    Unidad = ultima.Unidad,
                    EsEstable = estable,
                    FechaHora = ultima.FechaHora
                };

                _repo.RegistrarEvento(
                    usuario,
                    "Lectura",
                    $"{LecturaActual.Valor:F2}{LecturaActual.Unidad}(Estable: {LecturaActual.EsEstable})");
                return LecturaActual;
            }
            catch (Exception ex)
            {
                _repo.RegistrarEvento(usuario, "ErrorBalanza", ex.Message);
                throw;
            }
        }

        public bool Confirmar(string usuario)
        {
            if (LecturaActual == null || !LecturaActual.EsEstable)
            {
                return false;
            }

            PesajeConfirmado = new Pesaje
            {
                Usuario = usuario,
                Peso = LecturaActual.Valor,
                Unidad = LecturaActual.Unidad,
                FechaConfirmacion = DateTime.Now,
                Estado = EstadoPesaje.Confirmado
            };

            _repo.RegistrarEvento(
                usuario,
                "Confirmacion",
                $"Id = {PesajeConfirmado.IdUnico}, Peso={PesajeConfirmado.Peso:F2}{PesajeConfirmado.Unidad}");
            return true;
        }

        //Enivar peso confirmado a SAp
        public ResultadoSap EnviarSap()
        {
            Pesaje? pesaje = PesajeConfirmado;
            if (pesaje == null) 
            {
                return new ResultadoSap { Exitoso = false, Mensaje = "No hay un peso confirmado para enviar" };
            }
            //verifiacion para saber que la balanza mantiene el peso exacto
            LecturaPeso verificacion;
            try
            {
                verificacion = _lector.LeerPeso();
            }
            catch (Exception ex) 
            {
                _repo.RegistrarEvento(pesaje.Usuario, "ErrorBalanza", "Error al verificar antes de enviar" + ex.Message);
                return new ResultadoSap
                {
                    Exitoso = false,
                    Mensaje = "No se pudo verificar el peso actual en la balanza: " + ex.Message
                };
            }
            bool mismoPeso = verificacion.Valor == pesaje.Peso && string.Equals(verificacion.Unidad, pesaje.Unidad, StringComparison.OrdinalIgnoreCase);
            if (!verificacion.EsEstable || !mismoPeso) 
            {
                PesajeConfirmado = null;
                LecturaActual = verificacion;

                _repo.RegistrarEvento(
                    pesaje.Usuario,
                    "ConfirmacionInvalida",
                    $"Confirmado: { pesaje.Peso:F2}{pesaje.Unidad} | Actual:{ verificacion.Valor:F2} { verificacion.Unidad}(Estable: { verificacion.EsEstable})");
                    return new ResultadoSap
                    {
                        Exitoso = false,
                        ConfirmacionInvalida = true,
                        Mensaje = $"El peso cambió a {verificacion.Valor:F2}{verificacion.Unidad} Confirmacion anulada; vuelve a leer y confirmar"
                    };
            }
            PesajeConfirmado = null;
            LecturaActual = null;

            pesaje.Estado = EstadoPesaje.Pendiente;
            _repo.GuardarPesaje(pesaje);
            return IntentarEnvio(pesaje);
        }

        public (int Enviados, int Fallidos) ReenviarPendiente()
        {
            List<Pesaje> pendientes = _repo.ObtenerPendientes();
            int enviados = 0;
            int fallidos = 0;

            foreach (Pesaje pesaje in pendientes) 
            {
            ResultadoSap resultado = IntentarEnvio( pesaje );
                if (resultado.Exitoso)
                {
                    enviados++;
                }
                else
                {
                    fallidos++;
                }
            }
            return (enviados, fallidos);
        }

        public int ContarPendientes() => _repo.ContarPendientes();
        public List<RegistroBitacora> ObtenerBitacora(string? filtroEvento = null, int limite = 500) => _repo.ObtenerBitacora(filtroEvento, limite);
        public List<Pesaje> ObtenerHistorialPesajes(int limite = 500) => _repo.ObtenerTodosLosPesajes(limite);
        private ResultadoSap IntentarEnvio(Pesaje pesaje)
        {
            ResultadoSap resultado;
            try
            {
                resultado = _sap.EnviarPeso(pesaje);
            }
            catch (Exception ex)
            {
                resultado = new ResultadoSap
                {
                    Exitoso = false,
                    Mensaje = ex.Message
                };
            }
            pesaje.Intentos++;
            if (resultado.Exitoso)
            {
                pesaje.Estado = EstadoPesaje.Enviado;
                pesaje.DocumentoSap = resultado.NumeroDocumento;
                pesaje.UltimoError = "";
                _repo.ActualizarPesaje(pesaje);
                _repo.RegistrarEvento(
                    pesaje.Usuario,
                    "EnvioExitoso",
                    $"Id={pesaje.IdUnico}, Doc={pesaje.DocumentoSap}, Intentos={pesaje.Intentos}");
            }
            else
            {
                pesaje.Estado = EstadoPesaje.Pendiente;
                pesaje.UltimoError = resultado.Mensaje;
                _repo.ActualizarPesaje(pesaje);
                _repo.RegistrarEvento(
                    pesaje.Usuario,
                    "EnvioFallo",
                    $"Id = {pesaje.IdUnico}, Intentos={pesaje.Intentos}, Error={resultado.Mensaje}");
            }
            return resultado;
        }

    }
}
