using System;
using System.Collections.Generic;
using System.Text;
using System.IO.Ports;
using Sap.Modelos;
using Sap.Configuracion;

namespace Sap.Balanza
{
    public class LectorBalanzaSerial : IlectorBalanza, IDisposable
    {
        private readonly ConfiguracionBalanza _config;
        private SerialPort? _puerto;

        public LectorBalanzaSerial(ConfiguracionBalanza config)
        { 
        _config = config;
        }

        public void abrir() 
        {
            if (_puerto != null && _puerto.IsOpen) 
            {
                return;
            }

            _puerto = new SerialPort(_config.PuertoCom, _config.BaudRate, _config.Paridad, _config.DataBits, _config.BitsParada)
            {
                Encoding = Encoding.ASCII,
                NewLine = _config.FinDeLinea,
                ReadTimeout = _config.TimeouMs,
                WriteTimeout = _config.TimeouMs,
                DtrEnable = true,
                RtsEnable = true
            };
            _puerto.Open();
        }

        public LecturaPeso LeerPeso()
        {
            if (_puerto == null || !_puerto.IsOpen)
            {
                throw new InvalidOperationException($"El puerto {_config.PuertoCom} no está abierto");
            }
            try
            {
                _puerto.DiscardInBuffer();
                string trama;
                if (_config.ModoContinuo)
                {
                    _puerto.ReadLine();
                    trama = _puerto.ReadLine();
                }
                else
                {
                    _puerto.Write(_config.ComandoSolicitud + _config.FinDeLinea);
                    trama = _puerto.ReadLine();
                }
                return InterpretadorTrama.Parsear(trama);
            }
            catch (TimeoutException) 
            {
                throw new TimeoutException($"La balanza no respondió en {_config.PuertoCom} dentro de {_config.TimeouMs} ms.");
            }
        }

        public void cerrar()
        {
            if (_puerto != null) 
            {
                if (_puerto.IsOpen) 
                {
                    _puerto.Close();
                }
                _puerto.Dispose();
                _puerto = null;
            }
        }
        public void Dispose() => cerrar();

    }
}
