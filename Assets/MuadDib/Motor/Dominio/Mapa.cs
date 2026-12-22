using System;
using System.Collections.Generic;

namespace MuadDib.Motor.Dominio
{
    public enum TipoLugar
    {
        Vivienda,
        Empresa,
        Plaza
    }

    /// <summary>Un lugar del mapa: una vivienda, el local de una empresa o una plaza.</summary>
    public sealed class Lugar
    {
        public int Id { get; internal set; }
        public TipoLugar Tipo { get; internal set; }
        /// <summary>Centro del lugar.</summary>
        public int X { get; internal set; }
        public int Y { get; internal set; }
        /// <summary>Planta del lugar: vértices (x, y) alternados, sin repetir el primero al final.</summary>
        public int[] Contorno { get; internal set; }
        /// <summary>Nodo de la red de calles por el que se entra y se sale.</summary>
        public int NodoAcceso { get; internal set; }
        /// <summary>Empresa que ocupa el lugar, o -1.</summary>
        public int EmpresaId { get; internal set; } = -1;
    }

    /// <summary>Un tramo de calle entre dos nodos de la red.</summary>
    public readonly struct Calle
    {
        public int NodoA { get; }
        public int NodoB { get; }
        public int Ancho { get; }

        public Calle(int nodoA, int nodoB, int ancho)
        {
            NodoA = nodoA;
            NodoB = nodoB;
            Ancho = ancho;
        }
    }

    /// <summary>
    /// Geografía del mundo: una red de calles (nodos y tramos), lugares y rutas a pie.
    /// Puede venir de un plano real de OpenStreetMap o de un damero sintético; quienes la
    /// usan no distinguen. Todas las coordenadas son enteras, en decímetros
    /// (<see cref="UnidadesPorMetro"/>), con el origen en la esquina suroeste.
    /// </summary>
    public sealed class Mapa
    {
        public const int UnidadesPorMetro = 10;

        internal readonly List<int> NodosX = new List<int>();
        internal readonly List<int> NodosY = new List<int>();
        internal readonly List<Calle> ListaCalles = new List<Calle>();
        internal readonly List<Lugar> ListaLugares = new List<Lugar>();
        internal readonly List<int[]> ListaEdificiosDeFondo = new List<int[]>();
        internal readonly List<int[]> ListaAreasVerdes = new List<int[]>();

        // Red de calles en forma compacta: los vecinos del nodo n están en [_inicio[n], _inicio[n + 1]).
        private int[] _inicio;
        private int[] _vecino;
        private int[] _largo;
        // Árbol de caminos mínimos hacia cada nodo de destino ya consultado. Solo se consulta por clave.
        private readonly Dictionary<int, int[]> _haciaDestino = new Dictionary<int, int[]>();

        public string Nombre { get; internal set; } = "";
        /// <summary>Origen de los datos y su atribución, para mostrar junto al mapa.</summary>
        public string Fuente { get; internal set; } = "";
        public int Ancho { get; internal set; }
        public int Largo { get; internal set; }
        public int PlazaId { get; internal set; } = -1;

        public int CantidadNodos => NodosX.Count;
        public int NodoX(int nodo) => NodosX[nodo];
        public int NodoY(int nodo) => NodosY[nodo];
        public IReadOnlyList<Calle> Calles => ListaCalles;
        public IReadOnlyList<Lugar> Lugares => ListaLugares;
        /// <summary>Edificios que nadie de la simulación ocupa: solo se dibujan.</summary>
        public IReadOnlyList<int[]> EdificiosDeFondo => ListaEdificiosDeFondo;
        public IReadOnlyList<int[]> AreasVerdes => ListaAreasVerdes;

        internal int AgregarNodo(int x, int y)
        {
            NodosX.Add(x);
            NodosY.Add(y);
            return NodosX.Count - 1;
        }

        /// <summary>Deja lista la red para calcular rutas. Hay que llamarlo al terminar de agregar calles.</summary>
        internal void CerrarRed()
        {
            int n = NodosX.Count;
            var grado = new int[n + 1];
            for (int i = 0; i < ListaCalles.Count; i++)
            {
                grado[ListaCalles[i].NodoA]++;
                grado[ListaCalles[i].NodoB]++;
            }
            _inicio = new int[n + 1];
            for (int i = 0; i < n; i++) _inicio[i + 1] = _inicio[i] + grado[i];
            _vecino = new int[_inicio[n]];
            _largo = new int[_inicio[n]];
            var puesto = new int[n];
            for (int i = 0; i < ListaCalles.Count; i++)
            {
                Calle c = ListaCalles[i];
                int largo = Distancia(NodosX[c.NodoA], NodosY[c.NodoA], NodosX[c.NodoB], NodosY[c.NodoB]);
                _vecino[_inicio[c.NodoA] + puesto[c.NodoA]] = c.NodoB;
                _largo[_inicio[c.NodoA] + puesto[c.NodoA]++] = largo;
                _vecino[_inicio[c.NodoB] + puesto[c.NodoB]] = c.NodoA;
                _largo[_inicio[c.NodoB] + puesto[c.NodoB]++] = largo;
            }
            _haciaDestino.Clear();
        }

        /// <summary>Distancia euclidiana entera (raíz truncada), sin punto flotante.</summary>
        internal static int Distancia(int x1, int y1, int x2, int y2)
        {
            long dx = x2 - x1, dy = y2 - y1;
            long cuadrado = dx * dx + dy * dy;
            long r = (long)Math.Sqrt(cuadrado);
            while (r * r > cuadrado) r--;
            while ((r + 1) * (r + 1) <= cuadrado) r++;
            return (int)r;
        }

        /// <summary>Nodo de la red más cercano a un punto (el de menor identificador si hay empate).</summary>
        internal int NodoCercano(int x, int y)
        {
            int mejor = -1;
            long mejorDistancia = long.MaxValue;
            for (int i = 0; i < NodosX.Count; i++)
            {
                long dx = NodosX[i] - x, dy = NodosY[i] - y;
                long d = dx * dx + dy * dy;
                if (d < mejorDistancia) { mejorDistancia = d; mejor = i; }
            }
            return mejor;
        }

        /// <summary>
        /// Ruta a pie más corta entre dos lugares, como puntos (x, y) alternados que se
        /// agregan a <paramref name="puntos"/>: centro del origen, nodos de la red, centro del destino.
        /// </summary>
        public void Ruta(int desde, int hasta, List<int> puntos)
        {
            Lugar a = ListaLugares[desde];
            Lugar b = ListaLugares[hasta];
            puntos.Add(a.X);
            puntos.Add(a.Y);
            if (desde == hasta) return;

            int[] siguiente = ArbolHacia(b.NodoAcceso);
            int nodo = a.NodoAcceso;
            int pasos = 0;
            while (nodo >= 0 && pasos++ <= NodosX.Count)
            {
                puntos.Add(NodosX[nodo]);
                puntos.Add(NodosY[nodo]);
                if (nodo == b.NodoAcceso) break;
                nodo = siguiente[nodo]; // -1 si no hay camino: se va directo al destino
            }
            puntos.Add(b.X);
            puntos.Add(b.Y);
        }

        /// <summary>
        /// Para cada nodo, el nodo siguiente en su camino más corto hacia <paramref name="destino"/>
        /// (Dijkstra). Los empates se resuelven por identificador de nodo, así que el
        /// resultado es único.
        /// </summary>
        private int[] ArbolHacia(int destino)
        {
            if (_haciaDestino.TryGetValue(destino, out int[] conocido)) return conocido;
            int n = NodosX.Count;
            var siguiente = new int[n];
            var distancia = new long[n];
            for (int i = 0; i < n; i++) { siguiente[i] = -1; distancia[i] = long.MaxValue; }
            distancia[destino] = 0;

            // Montículo binario de (distancia, nodo), ordenado por distancia y luego por nodo.
            var monticuloD = new List<long> { 0 };
            var monticuloN = new List<int> { destino };
            while (monticuloN.Count > 0)
            {
                long d = monticuloD[0];
                int u = monticuloN[0];
                int ultimo = monticuloN.Count - 1;
                monticuloD[0] = monticuloD[ultimo];
                monticuloN[0] = monticuloN[ultimo];
                monticuloD.RemoveAt(ultimo);
                monticuloN.RemoveAt(ultimo);
                for (int i = 0; ;)
                {
                    int hijo = 2 * i + 1;
                    if (hijo >= monticuloN.Count) break;
                    if (hijo + 1 < monticuloN.Count && Menor(monticuloD, monticuloN, hijo + 1, hijo)) hijo++;
                    if (!Menor(monticuloD, monticuloN, hijo, i)) break;
                    Intercambiar(monticuloD, monticuloN, hijo, i);
                    i = hijo;
                }
                if (d > distancia[u]) continue;

                for (int k = _inicio[u]; k < _inicio[u + 1]; k++)
                {
                    int v = _vecino[k];
                    long nueva = d + _largo[k];
                    if (nueva < distancia[v] || (nueva == distancia[v] && u < siguiente[v]))
                    {
                        bool mejora = nueva < distancia[v];
                        distancia[v] = nueva;
                        siguiente[v] = u;
                        if (!mejora) continue;
                        monticuloD.Add(nueva);
                        monticuloN.Add(v);
                        for (int i = monticuloN.Count - 1; i > 0;)
                        {
                            int padre = (i - 1) / 2;
                            if (!Menor(monticuloD, monticuloN, i, padre)) break;
                            Intercambiar(monticuloD, monticuloN, i, padre);
                            i = padre;
                        }
                    }
                }
            }
            _haciaDestino[destino] = siguiente;
            return siguiente;
        }

        private static bool Menor(List<long> d, List<int> n, int a, int b)
        {
            return d[a] < d[b] || (d[a] == d[b] && n[a] < n[b]);
        }

        private static void Intercambiar(List<long> d, List<int> n, int a, int b)
        {
            long td = d[a]; d[a] = d[b]; d[b] = td;
            int tn = n[a]; n[a] = n[b]; n[b] = tn;
        }

        /// <summary>Rectángulo centrado, como contorno.</summary>
        internal static int[] Rectangulo(int x, int y, int ancho, int largo)
        {
            int a = ancho / 2, l = largo / 2;
            return new[] { x - a, y - l, x + a, y - l, x + a, y + l, x - a, y + l };
        }
    }
}
