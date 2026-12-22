using System.Collections.Generic;
using MuadDib.Motor.Azar;
using MuadDib.Motor.Dominio;
using MuadDib.Motor.Nucleo;

namespace MuadDib.Motor.Escenarios
{
    /// <summary>
    /// Arma el mapa de una corrida. Con un <see cref="Plano"/> real (OpenStreetMap) reparte
    /// las empresas y las viviendas en sus edificios; sin plano, traza un damero sintético.
    ///
    /// El reparto usa un flujo de azar propio, así que el mapa no altera la historia
    /// económica: la misma semilla da los mismos contratos y pagos con cualquier plano.
    /// </summary>
    public static class GeneradorMapa
    {
        private static readonly ulong DominioMapa = DominioAzar.De("generador.mapa");
        private const int M = Mapa.UnidadesPorMetro;
        private const int HabitantesPorVivienda = 3;

        public static void Trazar(EstadoMundo estado)
        {
            Plano plano = estado.Escenario.Plano;
            if (plano != null) DesdePlano(estado, plano);
            else Damero(estado);
        }

        // ------------------------------------------------------------------ plano real

        private static void DesdePlano(EstadoMundo estado, Plano plano)
        {
            Sociedad s = estado.Sociedad;
            var mapa = new Mapa { Nombre = plano.Nombre, Fuente = plano.Fuente, Ancho = plano.Ancho, Largo = plano.Largo };
            s.Mapa = mapa;
            for (int i = 0; i < plano.NodosX.Count; i++) mapa.AgregarNodo(plano.NodosX[i], plano.NodosY[i]);
            for (int i = 0; i < plano.Calles.Count; i += 3)
                mapa.ListaCalles.Add(new Calle(plano.Calles[i], plano.Calles[i + 1], plano.Calles[i + 2]));
            mapa.CerrarRed();

            int n = plano.Edificios.Count;
            var cx = new int[n];
            var cy = new int[n];
            var superficie = new long[n];
            long sumaX = 0, sumaY = 0;
            for (int i = 0; i < n; i++)
            {
                Centro(plano.Edificios[i], out cx[i], out cy[i], out superficie[i]);
                sumaX += cx[i];
                sumaY += cy[i];
            }
            int centroX = (int)(sumaX / n), centroY = (int)(sumaY / n);

            // Plaza: el área verde más cercana al centro de los edificios; si no hay, un cuadrado ahí.
            int plazaVerde = -1;
            long mejor = long.MaxValue;
            for (int i = 0; i < plano.AreasVerdes.Count; i++)
            {
                Centro(plano.AreasVerdes[i], out int vx, out int vy, out long _);
                long d = Cuadrado(vx - centroX, vy - centroY);
                if (d < mejor) { mejor = d; plazaVerde = i; }
            }
            int[] contornoPlaza = plazaVerde >= 0 ? plano.AreasVerdes[plazaVerde] : Mapa.Rectangulo(centroX, centroY, 40 * M, 40 * M);
            Centro(contornoPlaza, out int plazaX, out int plazaY, out long _);
            mapa.PlazaId = Agregar(mapa, TipoLugar.Plaza, plazaX, plazaY, contornoPlaza);
            for (int i = 0; i < plano.AreasVerdes.Count; i++)
                if (i != plazaVerde) mapa.ListaAreasVerdes.Add(plano.AreasVerdes[i]);

            // Empresas: primero los edificios comerciales más cercanos a la plaza; si faltan, los demás.
            var orden = new List<int>();
            for (int i = 0; i < n; i++) orden.Add(i);
            orden.Sort((a, b) =>
            {
                int porUso = (plano.UsoEdificios[a] == UsoEdificio.Comercial ? 0 : 1).CompareTo(plano.UsoEdificios[b] == UsoEdificio.Comercial ? 0 : 1);
                if (porUso != 0) return porUso;
                int porDistancia = Cuadrado(cx[a] - plazaX, cy[a] - plazaY).CompareTo(Cuadrado(cx[b] - plazaX, cy[b] - plazaY));
                return porDistancia != 0 ? porDistancia : a.CompareTo(b);
            });
            // Si el plano tiene pocos edificios, las empresas comparten local y dejan al menos la mitad para viviendas.
            int locales = s.ListaEmpresas.Count <= n / 2 ? s.ListaEmpresas.Count : (n / 2 > 0 ? n / 2 : 1);
            var ocupado = new bool[n];
            for (int e = 0; e < s.ListaEmpresas.Count; e++)
            {
                int edificio = orden[e % locales];
                ocupado[edificio] = true;
                int id = Agregar(mapa, TipoLugar.Empresa, cx[edificio], cy[edificio], plano.Edificios[edificio]);
                mapa.ListaLugares[id].EmpresaId = e;
                s.ListaEmpresas[e].LugarId = id;
            }

            // Viviendas: edificios residenciales o sin clasificar de tamaño de casa, elegidos al azar.
            var candidatos = new List<int>();
            for (int i = 0; i < n; i++)
            {
                if (ocupado[i] || plano.UsoEdificios[i] == UsoEdificio.Comercial) continue;
                if (superficie[i] < 30L * M * M || superficie[i] > 1500L * M * M) continue;
                candidatos.Add(i);
            }
            if (candidatos.Count == 0)
                for (int i = 0; i < n; i++) if (!ocupado[i]) candidatos.Add(i);
            Pcg32 azar = estado.Azar.Flujo(DominioMapa, 0, 0);
            Barajar(candidatos, ref azar);
            int viviendas = (s.ListaHabitantes.Count + HabitantesPorVivienda - 1) / HabitantesPorVivienda;
            if (viviendas > candidatos.Count) viviendas = candidatos.Count; // menos edificios que hogares: más gente por edificio
            var idsViviendas = new List<int>();
            for (int v = 0; v < viviendas; v++)
            {
                int edificio = candidatos[v];
                ocupado[edificio] = true;
                idsViviendas.Add(Agregar(mapa, TipoLugar.Vivienda, cx[edificio], cy[edificio], plano.Edificios[edificio]));
            }
            for (int i = 0; i < n; i++)
                if (!ocupado[i]) mapa.ListaEdificiosDeFondo.Add(plano.Edificios[i]);

            RepartirHabitantes(s, idsViviendas, ref azar);
        }

        /// <summary>Centro (promedio de los vértices) y superficie de un polígono.</summary>
        private static void Centro(int[] contorno, out int x, out int y, out long superficie)
        {
            long sx = 0, sy = 0, doble = 0;
            int vertices = contorno.Length / 2;
            for (int i = 0; i < vertices; i++)
            {
                int j = (i + 1) % vertices;
                sx += contorno[2 * i];
                sy += contorno[2 * i + 1];
                doble += (long)contorno[2 * i] * contorno[2 * j + 1] - (long)contorno[2 * j] * contorno[2 * i + 1];
            }
            x = (int)(sx / vertices);
            y = (int)(sy / vertices);
            superficie = (doble < 0 ? -doble : doble) / 2;
        }

        private static long Cuadrado(long dx, long dy) => dx * dx + dy * dy;

        // ------------------------------------------------------------------ damero sintético

        private const int Paso = 60 * M;        // de eje de calle a eje de calle
        private const int AnchoCalle = 12 * M;
        private const int Manzana = Paso - AnchoCalle;

        /// <summary>Una plaza al centro, las empresas alrededor y las viviendas hacia afuera.</summary>
        private static void Damero(EstadoMundo estado)
        {
            Sociedad s = estado.Sociedad;
            var mapa = new Mapa { Nombre = "Pueblo sintético", Fuente = "trazado sintético en damero" };
            s.Mapa = mapa;

            int viviendas = (s.ListaHabitantes.Count + HabitantesPorVivienda - 1) / HabitantesPorVivienda;
            int sitiosNecesarios = viviendas + s.ListaEmpresas.Count;
            int lado = 2;
            while (lado * lado * 4 - 4 < sitiosNecesarios) lado++; // cuatro sitios por manzana, menos la de la plaza
            mapa.Ancho = lado * Paso;
            mapa.Largo = lado * Paso;

            // Red: nodos en las esquinas y frente a cada sitio, para que se salga de frente a la calle.
            int[] cortes = { 0, AnchoCalle / 2 + Manzana / 4, AnchoCalle / 2 + 3 * Manzana / 4 };
            var posiciones = new List<int>();
            for (int k = 0; k < lado; k++)
                for (int c = 0; c < cortes.Length; c++) posiciones.Add(k * Paso + cortes[c]);
            posiciones.Add(lado * Paso);
            var nodoEn = new Dictionary<long, int>();
            for (int k = 0; k <= lado; k++)
            {
                int anteriorV = -1, anteriorH = -1;
                for (int i = 0; i < posiciones.Count; i++)
                {
                    int v = NodoEn(mapa, nodoEn, k * Paso, posiciones[i]);
                    if (anteriorV >= 0) mapa.ListaCalles.Add(new Calle(anteriorV, v, AnchoCalle));
                    anteriorV = v;
                    int h = NodoEn(mapa, nodoEn, posiciones[i], k * Paso);
                    if (anteriorH >= 0) mapa.ListaCalles.Add(new Calle(anteriorH, h, AnchoCalle));
                    anteriorH = h;
                }
            }
            mapa.CerrarRed();

            int centro = lado / 2;
            int plazaX = centro * Paso + Paso / 2, plazaY = centro * Paso + Paso / 2;
            mapa.PlazaId = Agregar(mapa, TipoLugar.Plaza, plazaX, plazaY, Mapa.Rectangulo(plazaX, plazaY, Manzana, Manzana));

            // Sitios disponibles, del centro hacia afuera (orden total: distancia y luego posición).
            var sitios = new List<int[]>();
            for (int by = 0; by < lado; by++)
                for (int bx = 0; bx < lado; bx++)
                {
                    if (bx == centro && by == centro) continue;
                    for (int q = 0; q < 4; q++)
                    {
                        int x = bx * Paso + AnchoCalle / 2 + Manzana / 4 + (q % 2) * (Manzana / 2);
                        int y = by * Paso + AnchoCalle / 2 + Manzana / 4 + (q / 2) * (Manzana / 2);
                        sitios.Add(new[] { x, y, sitios.Count });
                    }
                }
            long mitadX = mapa.Ancho / 2, mitadY = mapa.Largo / 2;
            sitios.Sort((a, b) =>
            {
                int porDistancia = Cuadrado(a[0] - mitadX, a[1] - mitadY).CompareTo(Cuadrado(b[0] - mitadX, b[1] - mitadY));
                return porDistancia != 0 ? porDistancia : a[2].CompareTo(b[2]);
            });

            int siguiente = 0;
            for (int e = 0; e < s.ListaEmpresas.Count; e++, siguiente++)
            {
                int x = sitios[siguiente][0], y = sitios[siguiente][1];
                int id = Agregar(mapa, TipoLugar.Empresa, x, y, Mapa.Rectangulo(x, y, 18 * M, 18 * M));
                mapa.ListaLugares[id].EmpresaId = e;
                s.ListaEmpresas[e].LugarId = id;
            }
            var idsViviendas = new List<int>();
            for (int v = 0; v < viviendas; v++, siguiente++)
            {
                int x = sitios[siguiente][0], y = sitios[siguiente][1];
                idsViviendas.Add(Agregar(mapa, TipoLugar.Vivienda, x, y, Mapa.Rectangulo(x, y, 12 * M, 12 * M)));
            }

            Pcg32 azar = estado.Azar.Flujo(DominioMapa, 0, 0);
            RepartirHabitantes(s, idsViviendas, ref azar);
        }

        private static int NodoEn(Mapa mapa, Dictionary<long, int> nodoEn, int x, int y)
        {
            long clave = (long)x * 1000000 + y;
            if (!nodoEn.TryGetValue(clave, out int nodo))
            {
                nodo = mapa.AgregarNodo(x, y);
                nodoEn[clave] = nodo;
            }
            return nodo;
        }

        // ------------------------------------------------------------------ común

        private static int Agregar(Mapa mapa, TipoLugar tipo, int x, int y, int[] contorno)
        {
            mapa.ListaLugares.Add(new Lugar
            {
                Id = mapa.ListaLugares.Count, Tipo = tipo, X = x, Y = y, Contorno = contorno, NodoAcceso = mapa.NodoCercano(x, y)
            });
            return mapa.ListaLugares.Count - 1;
        }

        /// <summary>Barajado de Fisher-Yates con el PRNG de la corrida.</summary>
        private static void Barajar(List<int> lista, ref Pcg32 azar)
        {
            for (int i = lista.Count - 1; i > 0; i--)
            {
                int j = azar.Entero(i + 1);
                int t = lista[i];
                lista[i] = lista[j];
                lista[j] = t;
            }
        }

        /// <summary>Reparte a los habitantes, en orden al azar, de a partes iguales entre las viviendas.</summary>
        private static void RepartirHabitantes(Sociedad s, List<int> idsViviendas, ref Pcg32 azar)
        {
            var orden = new List<int>();
            for (int i = 0; i < s.ListaHabitantes.Count; i++) orden.Add(i);
            Barajar(orden, ref azar);
            for (int i = 0; i < orden.Count; i++)
                s.ListaHabitantes[orden[i]].ViviendaId = idsViviendas[(int)((long)i * idsViviendas.Count / orden.Count)];
        }
    }
}
