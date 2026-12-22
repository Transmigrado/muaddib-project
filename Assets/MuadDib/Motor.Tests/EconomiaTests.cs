using System.Collections.Generic;
using MuadDib.Motor.Dominio;
using MuadDib.Motor.Escenarios;
using MuadDib.Motor.Medicion;
using MuadDib.Motor.Nucleo;
using NUnit.Framework;

namespace MuadDib.Motor.Tests
{
    /// <summary>La economía real (producción, precios, consumo) y la medición del impacto.</summary>
    public class EconomiaTests
    {
        private static Simulacion Correr(bool reforma, int dias, long recuperacion = -1)
        {
            Simulacion sim = Corrida.Crear(reforma ? CatalogoEscenarios.Chile2028Jornada36() : CatalogoEscenarios.Chile2028(), 2028UL);
            if (recuperacion >= 0) sim.Intervenir("RecuperacionProductividadPorCien", recuperacion);
            sim.Avanzar(dias);
            return sim;
        }

        [Test]
        public void LoProducidoSeVendeOQuedaEnBodega()
        {
            Sociedad s = Correr(true, 731).Estado.Sociedad;
            IReadOnlyList<EstadisticasMes> meses = s.Meses;
            for (int k = 1; k < meses.Count; k++)
            {
                Assert.AreEqual(meses[k - 1].Inventario + meses[k].Produccion - meses[k].Ventas, meses[k].Inventario, "mes " + k);
                Assert.Greater(meses[k].Produccion, 0);
                Assert.Greater(meses[k].IndicePrecios, 0);
                Assert.LessOrEqual(meses[k].ConsumoReal, meses[k].Ventas);
            }
            foreach (Empresa e in s.Empresas)
            {
                Assert.GreaterOrEqual(e.Inventario, 0);
                Assert.Greater(e.Precio, 0);
                Assert.GreaterOrEqual(e.DuenoId, 0);
            }
        }

        [Test]
        public void ElConsumoDeCadaPersonaSumaElDeLosHogares()
        {
            Sociedad s = Correr(false, 366).Estado.Sociedad;
            long unidades = 0, gasto = 0, minutos = 0, retiros = 0;
            foreach (Habitante h in s.Habitantes)
            {
                unidades += h.UnidadesConsumidas;
                gasto += h.GastoConsumo;
                minutos += h.MinutosTrabajados;
                retiros += h.Retiros;
                Assert.LessOrEqual(h.DiasConContrato, 366);
            }
            // 366 días desde el 1 de enero de 2028: la corrida termina justo al cerrar diciembre.
            long unidadesMes = 0, gastoMes = 0, minutosMes = 0, retirosMes = 0;
            foreach (EstadisticasMes m in s.Meses)
            {
                unidadesMes += m.ConsumoReal;
                gastoMes += m.GastoHogares;
                minutosMes += m.MinutosTrabajados;
                retirosMes += m.Retiros;
            }
            Assert.AreEqual(unidadesMes, unidades);
            Assert.AreEqual(gastoMes, gasto);
            Assert.AreEqual(minutosMes, minutos);
            Assert.AreEqual(retirosMes, retiros);
            Assert.Greater(retiros, 0, "las empresas reparten utilidades");
        }

        [Test]
        public void LaEconomiaBaseSeSostiene()
        {
            Sociedad s = Correr(false, 731).Estado.Sociedad;
            foreach (EstadisticasMes m in s.Meses)
            {
                Assert.Greater(m.Empleados, 400, m.Anio + "-" + m.Mes);
                Assert.AreEqual(0, m.DeudaPendiente, "ninguna empresa deja de pagar");
                Assert.That(m.IndicePrecios, Is.InRange(900, 1200));
            }
        }

        [Test]
        public void UnEscenarioComparadoConsigoMismoNoTieneImpacto()
        {
            InformeImpacto informe = Impacto.Comparar(Correr(true, 300), Correr(true, 300));
            foreach (LineaImpacto l in informe.Agregados) Assert.AreEqual(l.Base, l.Alt, l.Nombre);
            foreach (GrupoImpacto g in informe.Grupos)
            {
                Assert.AreEqual(g.ConsumoRealBase, g.ConsumoRealAlt);
                Assert.AreEqual(0, g.Ganan + g.Pierden + g.TrabajanMenos);
            }
            Assert.AreEqual(informe.GiniBasePorMil, informe.GiniAltPorMil);
        }

        [Test]
        public void AntesDeLaReformaNoHayImpacto()
        {
            InformeImpacto informe = Impacto.Comparar(Correr(false, 170), Correr(true, 170));
            Assert.AreEqual(0, informe.Grupos[0].Ganan + informe.Grupos[0].Pierden);
            Assert.AreEqual(informe.Grupos[0].MinutosBase, informe.Grupos[0].MinutosAlt);
        }

        [Test]
        public void LosGruposCubrenATodaLaPoblacion()
        {
            InformeImpacto informe = Impacto.Comparar(Correr(false, 60), Correr(true, 60));
            Assert.AreEqual(500, informe.Grupos[0].Personas);
            int enQuintiles = 0;
            for (int q = 1; q <= Impacto.Quintiles; q++) enQuintiles += informe.Grupos[q].Personas;
            Assert.AreEqual(500, enQuintiles + informe.Grupos[Impacto.Quintiles + 2].Personas);
            Assert.AreEqual(20, informe.Grupos[Impacto.Quintiles + 3].Personas);
        }

        [Test]
        public void LaRebajaDeJornadaSeNotaEnHorasPreciosYProduccion()
        {
            GrupoImpacto todos;
            InformeImpacto sinRecuperar = Impacto.Comparar(Correr(false, 731, 0), Correr(true, 731, 0));
            todos = sinRecuperar.Grupos[0];
            Assert.Less(todos.MinutosAlt, todos.MinutosBase, "se trabajan menos horas");
            Assert.Greater(todos.TrabajanMenos, 300);
            Assert.Greater(sinRecuperar.Agregados[0].Alt, sinRecuperar.Agregados[0].Base, "suben los precios");
            Assert.Less(sinRecuperar.Agregados[1].Alt, sinRecuperar.Agregados[1].Base, "baja la producción");

            // Si cada hora rinde lo suficiente para compensar, la producción casi no cambia.
            InformeImpacto recuperando = Impacto.Comparar(Correr(false, 731, 100), Correr(true, 731, 100));
            Assert.That(recuperando.Agregados[1].VariacionPorMil, Is.InRange(-15, 15));
            Assert.Less(recuperando.Grupos[0].MinutosAlt, recuperando.Grupos[0].MinutosBase);
        }

        [Test]
        public void ElGiniSeCalculaConEnteros()
        {
            Assert.AreEqual(0, Impacto.GiniPorMil(new long[] { 5, 5, 5, 5 }));
            Assert.AreEqual(750, Impacto.GiniPorMil(new long[] { 0, 0, 0, 4 }));
            Assert.AreEqual(0, Impacto.GiniPorMil(new long[] { 0, 0 }));
            Assert.AreEqual(100, Impacto.VariacionPorMil(1000, 1100));
            Assert.AreEqual(0, Impacto.VariacionPorMil(0, 50));
        }

        [Test]
        public void LasCorridasDeDistintoDiaNoSeComparan()
        {
            Assert.Throws<System.ArgumentException>(() => Impacto.Comparar(Correr(false, 10), Correr(true, 11)));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => Correr(false, 0, 101));
        }
    }
}
