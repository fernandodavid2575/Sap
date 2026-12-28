using System;
using System.Collections.Generic;
using System.Text;
using System.IO;
using System.IO.Ports;
using System.Text.Json;
namespace Sap.Configuracion
{
    public class ConfiguracionBalanza
    {
        public bool UsarSimulador { get; set; } = true;
        public string PuertoCom { get; set; } = "COM3";
        public int BaudRate { get; set; } = 9600;
        public int DataBits { get; set; } = 8;
        public Parity Paridad { get; set; } = Parity.None;
        public StopBits BitsParada { get; set; } = StopBits.One;


        //Cunado es true el peso se envia constantemente. SI no hay que pedirlo
        public bool ModoContinuo { get; set; } = true;
        public string ComandoSolicitud { get; set; } = "P";
        public string FinDeLinea { get; set; } = "\r\n";
        public int TimeouMs { get; set; } = 2000;

        private static string RutaArchivo => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SapPesaje", "balanza.json");

        public static ConfiguracionBalanza cargar() 
        {
            if (!File.Exists(RutaArchivo))
            { 
            return new ConfiguracionBalanza();
            }

            string json = File.ReadAllText(RutaArchivo);
            return JsonSerializer.Deserialize<ConfiguracionBalanza>(json) ?? new ConfiguracionBalanza();
        }
        public void Guardar() { 
        string? carpeta = Path.GetDirectoryName(RutaArchivo);
            if (!string.IsNullOrEmpty(carpeta)) 
            {
            Directory.CreateDirectory(carpeta);
            }
            string json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
        }
    }
}
