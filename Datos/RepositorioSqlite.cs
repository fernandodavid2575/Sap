using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Microsoft.Data.Sqlite;
using Sap.Modelos;
using System.Text;


namespace Sap.Datos
{
    public class RepositorioSqlite : IRepositorioPesaje
    {
        private readonly string _cadenaConexion;
        public string RutaBaseDatos { get; }

        public RepositorioSqlite(string? rutaArchivo = null) 
        {
            if(string.IsNullOrWhiteSpace(rutaArchivo))
            {
                string carpeta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SapPesaje");
                Directory.CreateDirectory(carpeta);
                rutaArchivo = Path.Combine(carpeta, "pesajes.db");
            }
            RutaBaseDatos = rutaArchivo;
            _cadenaConexion = $"Data Source={RutaBaseDatos}";
            InicializarTablas();
        }

        private void InicializarTablas() 
        {
            using var conexion = new SqliteConnection(_cadenaConexion);
            conexion.Open();

            using var comando = conexion.CreateCommand();
            comando.CommandText = @"
            CREATE TABLE IF NOT EXISTS Pesajes (
            IdUnico TEXT PRIMARY KEY,
            Usuario TEXT NOT NULL,
            Peso TEXT NOT NULL,
            Unidad TEXT NOT NULL,
            FechaConfirmacion TEXT NOT NULL,
            Estado INTEGER NOT NULL,
            Intentos TEXT NOT NULL,
            DocumentoSap TEXT NOT NULL,
            UltimoError TEXT NOT NULL);

            CREATE TABLE IF NOT EXISTS Bitacora (
            Id INTEGER PRIMARY KEY AUTOINCREMENT,
            FechaHora TEXT NOT NULL,
            Usuario TEXT NOT NULL,
            Evento TEXT NOT NULL,
            Detalle TEXT NOT NULL);";

            comando.ExecuteNonQuery();
        }

        public void GuardarPesaje(Pesaje pesaje)
        {
            using var conexion = new SqliteConnection(_cadenaConexion);
            conexion.Open();

            using var comando = conexion.CreateCommand();
            comando.CommandText = @"
            UPDATE Pesajes
            SET Estado = $estado,
                Intentos = $intentos,
                DocumentoSap = $doc,
                UltimoError = $error
            Where IdUnico = $id;";

            comando.Parameters.AddWithValue("$estado", (int)pesaje.Estado);
            comando.Parameters.AddWithValue("$intentos", pesaje.Intentos);
            comando.Parameters.AddWithValue("$doc", pesaje.DocumentoSap);
            comando.Parameters.AddWithValue("$error", pesaje.UltimoError);
            comando.Parameters.AddWithValue("$id", pesaje.IdUnico);

            comando.ExecuteNonQuery();
        }


        public List<Pesaje> ObtenerPendientes()
        {
            var lista = new List<Pesaje>();
            using var conexion = new SqliteConnection(_cadenaConexion);
            conexion.Open();

            using var comando = conexion.CreateCommand();
            comando.CommandText = @"
            SELECT IdUnico, Usuario, Peso, Unidad, FechaConfirmacion, Estado, Intentos, DocumentoSap, UltimoError
            FROM Pesajes
            WHERE Estado = $pendiente
            ORDER BY FechaConfirmacion ASC;";
            comando.Parameters.AddWithValue("$pendiente", (int)EstadoPesaje.Pendiente);

            using var lector = comando.ExecuteReader();
            while (lector.Read())
            {
                lista.Add(new Pesaje
                {
                    IdUnico = lector.GetString(0),
                    Usuario = lector.GetString(1),
                    Peso = decimal.Parse(lector.GetString(2), CultureInfo.InvariantCulture),
                    Unidad = lector.GetString(3),
                    FechaConfirmacion = DateTime.ParseExact(lector.GetString(4), "0", CultureInfo.InvariantCulture),
                    Estado = (EstadoPesaje)lector.GetInt32(5),
                    Intentos = lector.GetInt32(6),
                    DocumentoSap = lector.GetString(7),
                    UltimoError = lector.GetString(8)
                });
            }
            return lista;
        }


        public int ContarPendientes()
        {
            using var conexion = new SqliteConnection(_cadenaConexion);
            conexion.Open();
            using var comando = conexion.CreateCommand();
            comando.CommandText = "SELECT COUNT(*) FROM Pesajes WHERE Estado = $pendiente;";
            comando.Parameters.AddWithValue("$pendiente", (int)EstadoPesaje.Pendiente);
            
            return Convert.ToInt32(comando.ExecuteScalar());
            
        }

        public void RegistrarEvento(string usuario, string evento, string detalle)
        {
            using var conexion = new SqliteConnection(_cadenaConexion);
            conexion.Open();

            using var comando = conexion.CreateCommand();
            comando.CommandText = @"
        INSERT INTO Bitacora (FechaHora, Usuario, Evento, Detalle)
        VALUES (@fecha, @usuario, @evento, @detalle);";

            string fechaIso = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

            comando.Parameters.AddWithValue("@fecha", fechaIso);
            comando.Parameters.AddWithValue("@usuario", usuario ?? "");
            comando.Parameters.AddWithValue("@evento", evento ?? "");
            comando.Parameters.AddWithValue("@detalle", detalle ?? "");

            comando.ExecuteNonQuery();
        }


        //Metodo no implementado
        public void ActualizarPesaje(Pesaje pesaje)
        {
            throw new NotImplementedException();
        }

        public List<RegistroBitacora> ObtenerBitacora(string? filtroEvento = null, int limite = 500) 
        {
        var lista = new List<RegistroBitacora>();
            using var conexion = new SqliteConnection(_cadenaConexion);
            conexion.Open();

            using var comando = conexion.CreateCommand();
            bool filtrar = !string.IsNullOrWhiteSpace(filtroEvento);

            comando.CommandText = filtrar
                ? @"SELECT Id, FechaHora, Usuario, Evento, Detalle
                FROM Bitacora
                WHERE Evento = $evento
                ORDER BY Id DESC
                LIMIT $limite;"
                : @"SELECT Id, FechaHora, Usuario, Evento, Detalle 
                FROM Bitacora
                ORDER BY Id DESC
                LIMIT $limite;";
            if (filtrar)
            {
                comando.Parameters.AddWithValue("$evento", filtroEvento!);
            }
            comando.Parameters.AddWithValue("$limite", limite);
            using var lector = comando.ExecuteReader();
            while (lector.Read())
            {
                lista.Add(new RegistroBitacora
                {
                    Id = lector.GetInt64(0),
                    FechaHora = DateTime.Parse(lector.GetString(1), CultureInfo.InvariantCulture),
                    Usuario = lector.GetString(2),
                    Evento = lector.GetString(3),
                    Detalle = lector.GetString(4)
                });
            }
            return lista;
        }

        public List<Pesaje> ObtenerTodosLosPesajes(int limite = 500)
        { 
        var lista = new List<Pesaje>();
            using var conexion = new SqliteConnection(_cadenaConexion);
            conexion.Open();
            using var comando = conexion.CreateCommand();
            comando.CommandText = @"
                SELECT IdUnico, Usuario, Peso, Unidad, FechaConfirmacion, Estado, Intentos, DocumentoSap, UltimoError
                FROM Pesajes
                ORDER BY FechaConfirmacion DESC
                LIMIT $limite;";
            comando.Parameters.AddWithValue("$limite", limite);
            using var lector = comando.ExecuteReader();
            while (lector.Read())
            {
                lista.Add(new Pesaje
                {
                    IdUnico = lector.GetString(0),
                    Usuario = lector.GetString(1),
                    Peso = decimal.Parse(lector.GetString(2), CultureInfo.InvariantCulture),
                    FechaConfirmacion = DateTime.ParseExact(lector.GetString(4), "O", CultureInfo.InvariantCulture),
                    Estado = (EstadoPesaje)lector.GetInt32(5),
                    Intentos = lector.GetInt32(6),
                    DocumentoSap = lector.GetString(7),
                    UltimoError = lector.GetString(8)
                });
            }
            return lista;
        }

    }
}
