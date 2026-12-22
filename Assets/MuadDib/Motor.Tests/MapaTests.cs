using System;
using System.Collections.Generic;
using System.IO;
using MuadDib.Motor.Dominio;
using MuadDib.Motor.Escenarios;
using MuadDib.Motor.Nucleo;
using MuadDib.Motor.Tiempo;
using NUnit.Framework;

namespace MuadDib.Motor.Tests
{
    /// <summary>La geografía: damero sintético y planos reales de OpenStreetMap.</summary>
    public class MapaTests
    {
        /// <summary>
        /// Plano mínimo: una calle en L de 60 m + 40 m, tres edificios y una plaza.
        ///   nodos: 0 (0,0) — 1 (300,0) — 2 (600,0) — 3 (600,400)
        /// </summary>
        private const string PlanoDePrueba =
            "# prueba\nMAPA v1\nNOMBRE Plano de prueba\nFUENTE prueba\nTAMANO 1000 1000\n" +
            "N 0 0\nN 300 0\nN 600 0\nN 600 400\n" +
            "C 0 1 80\nC 1 2 80\nC 2 3 80\n" +
            "E C 500 100 580 100 580 180 500 180\n" +
            "E R 20 50 100 50 100 130 20 130\n" +
            "E G 640 380 720 380 720 460 640 460\n" +
            "V 250 60 350 60 350 160 250 160\n";

        private static Simulacion Crear(ulong semilla, Plano plano = null) => Corrida.Crear(CatalogoEscenarios.Chile2028(plano), semilla);

        private static Plano LeerPrueba() => Plano.Leer(new StringReader(PlanoDePrueba));

        private static double Largo(List<int> puntos)
        {
            double largo = 0;
            for (int i = 2; i < puntos.Count; i += 2)
                largo += Math.Sqrt(Math.Pow(puntos[i] - puntos[i - 2], 2) + Math.Pow(puntos[i + 1] - puntos[i - 1], 2));
            return largo;
        }

        [Test]
        public void EnElDameroCadaHabitanteTieneViviendaYCadaEmpresaSuLocal()
        {
            Sociedad s = Crear(2028UL).Estado.Sociedad;
            Mapa mapa = s.Mapa;
            Assert.AreEqual(TipoLugar.Plaza, mapa.Lugares[mapa.PlazaId].Tipo);

            var residentes = new Dictionary<int, int>();
            foreach (Habitante h in s.Habitantes)
            {
                Assert.AreEqual(TipoLugar.Vivienda, mapa.Lugares[h.ViviendaId].Tipo);
                residentes.TryGetValue(h.ViviendaId, out int n);
                residentes[h.ViviendaId] = n + 1;
            }
            foreach (int n in residentes.Values) Assert.LessOrEqual(n, 3);

            var locales = new HashSet<int>();
            foreach (Empresa e in s.Empresas)
            {
                Assert.AreEqual(TipoLugar.Empresa, mapa.Lugares[e.LugarId].Tipo);
                Assert.AreEqual(e.Id, mapa.Lugares[e.LugarId].EmpresaId);
                Assert.IsTrue(locales.Add(e.LugarId));
            }

            var ocupados = new HashSet<long>();
            foreach (Lugar l in mapa.Lugares)
            {
                Assert.IsTrue(ocupados.Add(l.X * 100000L + l.Y), "dos lugares en el mismo punto");
                Assert.That(l.X, Is.InRange(0, mapa.Ancho));
                Assert.That(l.Y, Is.InRange(0, mapa.Largo));
                Assert.That(l.NodoAcceso, Is.InRange(0, mapa.CantidadNodos - 1));
            }
        }

        [Test]
        public void EnElDameroLaRutaSigueLasCallesYEsLaMasCorta()
        {
            Sociedad s = Crear(2028UL).Estado.Sociedad;
            Mapa mapa = s.Mapa;
            foreach (int habitante in new[] { 0, 17, 123, 499 })
            {
                var puntos = new List<int>();
                Lugar desde = mapa.Lugares[s.Habitantes[habitante].ViviendaId];
                Lugar hasta = mapa.Lugares[s.Empresas[5].LugarId];
                mapa.Ruta(desde.Id, hasta.Id, puntos);

                Assert.AreEqual(desde.X, puntos[0]);
                Assert.AreEqual(desde.Y, puntos[1]);
                Assert.AreEqual(hasta.X, puntos[puntos.Count - 2]);
                Assert.AreEqual(hasta.Y, puntos[puntos.Count - 1]);
                // Sobre la red, cada tramo sigue una calle del damero (horizontal o vertical).
                for (int i = 4; i < puntos.Count - 2; i += 2)
                    Assert.IsTrue(puntos[i] == puntos[i - 2] || puntos[i + 1] == puntos[i - 1], "tramo en diagonal");
                // En un damero el camino más corto mide lo mismo que la distancia Manhattan entre los accesos.
                int manhattan = Math.Abs(mapa.NodoX(desde.NodoAcceso) - mapa.NodoX(hasta.NodoAcceso)) +
                                Math.Abs(mapa.NodoY(desde.NodoAcceso) - mapa.NodoY(hasta.NodoAcceso));
                puntos.RemoveRange(puntos.Count - 2, 2);
                puntos.RemoveRange(0, 2);
                Assert.AreEqual(manhattan, Largo(puntos), 0.5);
            }
        }

        [Test]
        public void ElLectorDePlanosLeeElFormato()
        {
            Plano plano = LeerPrueba();
            Assert.AreEqual("Plano de prueba", plano.Nombre);
            Assert.AreEqual(1000, plano.Ancho);
            Assert.AreEqual(4, plano.NodosX.Count);
            Assert.AreEqual(9, plano.Calles.Count);
            Assert.AreEqual(3, plano.Edificios.Count);
            Assert.AreEqual(UsoEdificio.Comercial, plano.UsoEdificios[0]);
            Assert.AreEqual(UsoEdificio.Residencial, plano.UsoEdificios[1]);
            Assert.AreEqual(UsoEdificio.SinClasificar, plano.UsoEdificios[2]);
            Assert.AreEqual(1, plano.AreasVerdes.Count);
        }

        [Test]
        public void ElLectorRechazaPlanosInvalidos()
        {
            Assert.Throws<FormatException>(() => Plano.Leer(new StringReader("N 0 0\n")));                          // sin encabezado
            Assert.Throws<FormatException>(() => Plano.Leer(new StringReader("MAPA v1\nN 0 0\nN 1 1\nC 0 5 80\n"))); // nodo inexistente
            Assert.Throws<FormatException>(() => Plano.Leer(new StringReader("MAPA v1\nN 0 0\nN 9 9\nC 0 1 80\nE R 1 1 2 2\n"))); // polígono de dos vértices
            Assert.Throws<FormatException>(() => Plano.Leer(new StringReader("MAPA v1\nN 0 0\nN 9 9\nC 0 1 80\n")));  // sin edificios
        }

        [Test]
        public void ConUnPlanoRealLasEmpresasVanAlComercioYLaPlazaAlAreaVerde()
        {
            Sociedad s = Crear(2028UL, LeerPrueba()).Estado.Sociedad;
            Mapa mapa = s.Mapa;
            Assert.AreEqual("Plano de prueba", mapa.Nombre);

            Lugar plaza = mapa.Lugares[mapa.PlazaId];
            Assert.AreEqual(300, plaza.X);
            Assert.AreEqual(110, plaza.Y);

            // La empresa 0 ocupa el edificio comercial; las viviendas, los otros dos (nunca el comercial).
            Lugar local = mapa.Lugares[s.Empresas[0].LugarId];
            Assert.AreEqual(540, local.X);
            Assert.AreEqual(140, local.Y);
            var viviendas = new HashSet<int>();
            foreach (Habitante h in s.Habitantes)
            {
                Lugar v = mapa.Lugares[h.ViviendaId];
                Assert.AreEqual(TipoLugar.Vivienda, v.Tipo);
                Assert.IsFalse(v.X == 540 && v.Y == 140);
                viviendas.Add(v.Id);
            }
            Assert.AreEqual(2, viviendas.Count);
        }

        [Test]
        public void LaRutaEnUnPlanoRealRecorreLaRed()
        {
            Sociedad s = Crear(2028UL, LeerPrueba()).Estado.Sociedad;
            Mapa mapa = s.Mapa;
            int casa = -1, otra = -1;
            foreach (Lugar l in mapa.Lugares)
            {
                if (l.Tipo != TipoLugar.Vivienda) continue;
                if (l.X == 60) casa = l.Id; else otra = l.Id;
            }
            // De la casa junto al nodo 0 a la casa junto al nodo 3: toda la L, 60 + 40 metros.
            var puntos = new List<int>();
            mapa.Ruta(casa, otra, puntos);
            CollectionAssert.AreEqual(new[] { 60, 90, 0, 0, 300, 0, 600, 0, 600, 400, 680, 420 }, puntos);
        }

        [Test]
        public void ElMapaNoAlteraLaHistoriaEconomica()
        {
            Simulacion damero = Crear(2028UL);
            Simulacion real = Crear(2028UL, LeerPrueba());
            damero.Avanzar(120);
            real.Avanzar(120);
            Assert.AreEqual(damero.Estado.Registro.Cantidad, real.Estado.Registro.Cantidad);
            Assert.AreEqual(damero.Estado.Libro.SumaDeSaldos(), real.Estado.Libro.SumaDeSaldos());
            IReadOnlyList<EstadisticasMes> a = damero.Estado.Sociedad.Meses, b = real.Estado.Sociedad.Meses;
            for (int i = 0; i < a.Count; i++)
            {
                Assert.AreEqual(a[i].Empleados, b[i].Empleados);
                Assert.AreEqual(a[i].MasaImponible, b[i].MasaImponible);
                Assert.AreEqual(a[i].SaldoEmpresas, b[i].SaldoEmpresas);
            }
        }

        [Test]
        public void ElMapaEsDeterministaYElMotorRegistraDondeCompraCadaUno()
        {
            Simulacion a = Crear(2028UL);
            Simulacion b = Crear(2028UL);
            for (int i = 0; i < a.Estado.Sociedad.Habitantes.Count; i++)
                Assert.AreEqual(a.Estado.Sociedad.Habitantes[i].ViviendaId, b.Estado.Sociedad.Habitantes[i].ViviendaId);
            a.Avanzar(15);
            int compras = 0;
            foreach (Habitante h in a.Estado.Sociedad.Habitantes)
                if (h.UltimaCompraTick == 14) compras++;
            Assert.Greater(compras, 400, "el día 14 es día de compras");
            Assert.IsTrue(a.Estado.Escenario.EsDiaLaboral(new Fecha(2028, 1, 3)));   // lunes
            Assert.IsFalse(a.Estado.Escenario.EsDiaLaboral(new Fecha(2028, 1, 1)));  // feriado
            Assert.IsFalse(a.Estado.Escenario.EsDiaLaboral(new Fecha(2028, 1, 8)));  // sábado
        }

        [Test]
        public void ElPlanoDePlazaNunoaSeCargaYTodosLleganATodasPartes()
        {
            string ruta = BuscarPlano("plaza-nunoa.txt");
            if (ruta == null) Assert.Ignore("No se encontró el plano en el disco (por ejemplo, dentro de un build).");
            Plano plano;
            using (var lector = new StreamReader(ruta)) plano = Plano.Leer(lector);
            Assert.Greater(plano.Edificios.Count, 500);

            Sociedad s = Crear(2028UL, plano).Estado.Sociedad;
            Mapa mapa = s.Mapa;
            StringAssert.Contains("OpenStreetMap", mapa.Fuente);
            var viviendas = new HashSet<int>();
            foreach (Habitante h in s.Habitantes) viviendas.Add(h.ViviendaId);
            Assert.AreEqual(167, viviendas.Count);

            // La red es conexa: de cada vivienda se llega por calles a cada empresa y a la plaza.
            var puntos = new List<int>();
            foreach (int vivienda in viviendas)
            {
                foreach (int destino in new[] { s.Empresas[0].LugarId, s.Empresas[19].LugarId, mapa.PlazaId })
                {
                    puntos.Clear();
                    mapa.Ruta(vivienda, destino, puntos);
                    Assert.GreaterOrEqual(puntos.Count, 6);
                    for (int i = 4; i < puntos.Count - 2; i += 2) // tramos sobre la red: nunca más de los 20 m del importador
                        Assert.LessOrEqual(Largo(new List<int> { puntos[i - 2], puntos[i - 1], puntos[i], puntos[i + 1] }), 205.0);
                    Assert.Less(Largo(puntos), 3 * (mapa.Ancho + mapa.Largo));
                }
            }
        }

        /// <summary>Busca el plano subiendo desde el directorio de trabajo (dotnet test) o desde la raíz del proyecto (Unity).</summary>
        private static string BuscarPlano(string archivo)
        {
            var carpeta = new DirectoryInfo(Directory.GetCurrentDirectory());
            for (int i = 0; i < 8 && carpeta != null; i++, carpeta = carpeta.Parent)
            {
                string ruta = Path.Combine(carpeta.FullName, "Assets", "MuadDib", "Datos", "Resources", "Mapas", archivo);
                if (File.Exists(ruta)) return ruta;
            }
            return null;
        }
    }
}
