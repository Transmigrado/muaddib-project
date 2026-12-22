using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace MuadDib.Motor.Escenarios
{
    /// <summary>Uso de un edificio según los datos de origen.</summary>
    public enum UsoEdificio
    {
        Residencial,
        Comercial,
        SinClasificar
    }

    /// <summary>
    /// Plano de un sector real: red de calles, edificios y áreas verdes, tal como lo deja
    /// <c>herramientas/importar_osm.py</c>. Coordenadas enteras en decímetros. Es geografía
    /// pura: todavía no dice quién vive ni quién trabaja en cada edificio.
    /// </summary>
    public sealed class Plano
    {
        public string Nombre { get; private set; } = "";
        public string Fuente { get; private set; } = "";
        public int Ancho { get; private set; }
        public int Largo { get; private set; }
        public List<int> NodosX { get; } = new List<int>();
        public List<int> NodosY { get; } = new List<int>();
        /// <summary>Tramos de calle: nodo A, nodo B y ancho, de a tres.</summary>
        public List<int> Calles { get; } = new List<int>();
        public List<UsoEdificio> UsoEdificios { get; } = new List<UsoEdificio>();
        public List<int[]> Edificios { get; } = new List<int[]>();
        public List<int[]> AreasVerdes { get; } = new List<int[]>();

        /// <summary>Lee un plano en formato "MAPA v1".</summary>
        public static Plano Leer(TextReader entrada)
        {
            var plano = new Plano();
            bool encabezado = false;
            string linea;
            int numero = 0;
            while ((linea = entrada.ReadLine()) != null)
            {
                numero++;
                if (linea.Length == 0 || linea[0] == '#') continue;
                try
                {
                    if (linea == "MAPA v1") { encabezado = true; continue; }
                    if (!encabezado) throw new FormatException("falta el encabezado MAPA v1");
                    if (linea.StartsWith("NOMBRE ", StringComparison.Ordinal)) { plano.Nombre = linea.Substring(7); continue; }
                    if (linea.StartsWith("FUENTE ", StringComparison.Ordinal)) { plano.Fuente = linea.Substring(7); continue; }
                    string[] campos = linea.Split(' ');
                    switch (campos[0])
                    {
                        case "TAMANO":
                            plano.Ancho = Entero(campos[1]);
                            plano.Largo = Entero(campos[2]);
                            break;
                        case "N":
                            plano.NodosX.Add(Entero(campos[1]));
                            plano.NodosY.Add(Entero(campos[2]));
                            break;
                        case "C":
                            int a = Entero(campos[1]), b = Entero(campos[2]);
                            if (a < 0 || b < 0 || a >= plano.NodosX.Count || b >= plano.NodosX.Count || a == b)
                                throw new FormatException("tramo entre nodos inexistentes");
                            plano.Calles.Add(a);
                            plano.Calles.Add(b);
                            plano.Calles.Add(Entero(campos[3]));
                            break;
                        case "E":
                            plano.UsoEdificios.Add(campos[1] == "R" ? UsoEdificio.Residencial
                                : campos[1] == "C" ? UsoEdificio.Comercial : UsoEdificio.SinClasificar);
                            plano.Edificios.Add(Poligono(campos, 2));
                            break;
                        case "V":
                            plano.AreasVerdes.Add(Poligono(campos, 1));
                            break;
                        default:
                            throw new FormatException("registro desconocido «" + campos[0] + "»");
                    }
                }
                catch (Exception error) when (error is FormatException || error is IndexOutOfRangeException)
                {
                    throw new FormatException("Plano inválido en la línea " + numero + ": " + error.Message);
                }
            }
            if (plano.NodosX.Count == 0 || plano.Calles.Count == 0) throw new FormatException("El plano no tiene red de calles.");
            if (plano.Edificios.Count == 0) throw new FormatException("El plano no tiene edificios.");
            return plano;
        }

        private static int Entero(string texto) => int.Parse(texto, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);

        private static int[] Poligono(string[] campos, int desde)
        {
            int cantidad = campos.Length - desde;
            if (cantidad < 6 || cantidad % 2 != 0) throw new FormatException("polígono con menos de tres vértices");
            var puntos = new int[cantidad];
            for (int i = 0; i < cantidad; i++) puntos[i] = Entero(campos[desde + i]);
            return puntos;
        }
    }
}
