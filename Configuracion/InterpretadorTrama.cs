using System;
using System.Collections.Generic;
using System.Text;
using System.Globalization;
using Sap.Modelos;
using System.Text.RegularExpressions;
namespace Sap.Configuracion
{
    public static class InterpretadorTrama
    {
        //Extraer numero con cualquier signo
        private static readonly Regex RegexPeso = new(@"([+-]?\s*\d+(?:[.,]\d+)?)\s*([a-zA-Z]{1,4})?", RegexOptions.Compiled);

        public static LecturaPeso Parsear(string tramaCruda)
        {
            if (string.IsNullOrWhiteSpace(tramaCruda))
            {
                throw new FormatException("La balanza envió trama vacía");
            }
            string texto = tramaCruda.Trim();
            string mayus = texto.ToUpperInvariant();

            //Detectar marcas de inestabilidad
            //US = Unstable, DYN = Dynamic, SD = Mettler Dynamic, ? = en movimiento
            bool esInestable = mayus.StartsWith("US") || mayus.StartsWith("SD") || mayus.Contains("DYN") || mayus.Contains("UNSTABLE") || mayus.Contains("?");

            Match coincidencia = RegexPeso.Match(texto);
            if (!coincidencia.Success)
            {
                throw new FormatException($"No se pudo interpretar la trama de la balanza: '{texto}'");
            }

            string numeroTexto = coincidencia.Groups[1].Value
                .Replace(" ", "")
                .Replace(',', '.');

            if (!decimal.TryParse(numeroTexto, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal valor))
                {
                
                    throw new FormatException($"Valor numerico invalido en trama: '{texto}");
                
            }
            
            string unidad = coincidencia.Groups[2].Success && !string.IsNullOrWhiteSpace(coincidencia.Groups[2].Value)
                ? coincidencia.Groups[2].Value.ToLowerInvariant()
                : "kg";
            return new LecturaPeso 
            { 
            Valor = valor,
            Unidad = unidad,
            EsEstable = !esInestable,
            FechaHora = DateTime.Now
            };
        }
    }
}
