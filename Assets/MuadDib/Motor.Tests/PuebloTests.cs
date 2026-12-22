using System.Collections.Generic;
using MuadDib.Motor.Dominio;
using MuadDib.Motor.Escenarios;
using MuadDib.Motor.Legal;
using MuadDib.Motor.Nucleo;
using MuadDib.Motor.Reglas;
using MuadDib.Motor.Tiempo;
using NUnit.Framework;

namespace MuadDib.Motor.Tests
{
    /// <summary>La simulación completa del pueblo: dos años, escenario base y alternativo.</summary>
    public class PuebloTests
    {
        private const int DosAnios = 731;

        // Las corridas de dos años se comparten entre tests: son deterministas y nadie las modifica.
        private static Simulacion _base;
        private static Simulacion _alternativo;

        private static Simulacion Base => _base ?? (_base = Correr(CatalogoEscenarios.Chile2028(), 2028UL, DosAnios));
        private static Simulacion Alternativo =>
            _alternativo ?? (_alternativo = Correr(CatalogoEscenarios.Chile2028Jornada36(), 2028UL, DosAnios));

        private static Simulacion Correr(Escenario escenario, ulong semilla, int dias)
        {
            Simulacion sim = Corrida.Crear(escenario, semilla);
            sim.Avanzar(dias);
            return sim;
        }

        [Test]
        public void ElPuebloTieneElTamanioPedido()
        {
            Sociedad s = Base.Estado.Sociedad;
            Assert.AreEqual(500, s.Habitantes.Count);
            Assert.AreEqual(20, s.Empresas.Count);
            Assert.AreEqual(24, s.Meses.Count);
            Assert.AreEqual(new Fecha(2030, 1, 1), Base.Estado.Fecha);
        }

        [Test]
        public void MismaSemillaMismaHistoria()
        {
            Simulacion otra = Correr(CatalogoEscenarios.Chile2028(), 2028UL, DosAnios);
            Assert.AreEqual(Base.Estado.Registro.Huella, otra.Estado.Registro.Huella);
            Assert.AreEqual(Base.Estado.Huella(), otra.Estado.Huella());
            Assert.AreEqual(Base.Estado.Registro.Cantidad, otra.Estado.Registro.Cantidad);
        }

        [Test]
        public void DistintaSemillaDistintaHistoria()
        {
            Simulacion otra = Correr(CatalogoEscenarios.Chile2028(), 7UL, 120);
            Simulacion misma = Correr(CatalogoEscenarios.Chile2028(), 2028UL, 120);
            Assert.AreNotEqual(misma.Estado.Registro.Huella, otra.Estado.Registro.Huella);
        }

        [Test]
        public void ElDineroSeConserva()
        {
            foreach (Simulacion sim in new[] { Base, Alternativo })
            {
                // La única emisión es la dotación inicial; Avanzar verifica el invariante cada día.
                Assert.AreEqual(sim.Estado.Libro.TotalEmitido, sim.Estado.Libro.SumaDeSaldos());
                foreach (var evento in sim.Estado.Registro.Eventos)
                    if (evento.Tipo == Dinero.LibroMayor.EventoEmision) Assert.AreEqual(0, evento.Tick);
            }
            Assert.AreEqual(Base.Estado.Libro.TotalEmitido, Alternativo.Estado.Libro.TotalEmitido);
        }

        [Test]
        public void TodaLiquidacionRespetaElMinimoLaGratificacionYElImpuesto()
        {
            foreach (Simulacion sim in new[] { Base, Alternativo })
            {
                Assert.Greater(sim.Estado.Sociedad.Liquidaciones.Count, 8000);
                foreach (Liquidacion l in sim.Estado.Sociedad.Liquidaciones)
                {
                    HechosLiquidacion h = l.Hechos;
                    Assert.IsTrue(Remuneraciones.SueldoRespetaMinimo(h.SueldoBase, h.IngresoMinimo, h.JornadaSemanal, h.JornadaMaxima));
                    Assert.LessOrEqual(h.JornadaSemanal, h.JornadaMaxima);
                    Assert.AreEqual(ValidadorLiquidacion.GratificacionDebida(h), h.GratificacionDeclarada);
                    Assert.AreEqual(ValidadorLiquidacion.ImpuestoEsperado(h), h.ImpuestoDeclarado);
                    Assert.AreEqual(l.Imponible - h.CotizacionesObligatorias - h.ImpuestoDeclarado, l.Liquido);
                }
            }
        }

        [Test]
        public void ElAuditorSoloEncuentraLosIncumplimientosModelados()
        {
            // El motor calcula con las reglas legales, así que los únicos hallazgos posibles son
            // las conductas de incumplimiento del modelo: horas extra sin recargo y finiquitos tardíos.
            var permitidos = new HashSet<CodigoObservacion>
            {
                CodigoObservacion.HorasExtraInferiores, CodigoObservacion.FueraDePlazoEnAmbasLecturas,
                CodigoObservacion.PlazoDependeDeLectura, CodigoObservacion.DespidoSinEfectoPorCotizaciones,
                CodigoObservacion.Tope45DependeDeLectura
            };
            foreach (Simulacion sim in new[] { Base, Alternativo })
            {
                Assert.Greater(sim.Estado.Sociedad.Hallazgos.Count, 0);
                foreach (Hallazgo h in sim.Estado.Sociedad.Hallazgos)
                    Assert.IsTrue(permitidos.Contains(h.Observacion.Codigo), h.Observacion.ToString());
            }
        }

        [Test]
        public void SinIncumplimientoNoHayHallazgosDeHorasExtra()
        {
            Escenario escenario = CatalogoEscenarios.Chile2028();
            Simulacion sim = Corrida.Crear(escenario, 2028UL);
            sim.Intervenir("ProbHorasExtraSinRecargoPorMil", 0);
            sim.Avanzar(200);
            Assert.Greater(sim.Estado.Sociedad.Liquidaciones.Count, 2000);
            foreach (Hallazgo h in sim.Estado.Sociedad.Hallazgos)
                Assert.AreNotEqual(CodigoObservacion.HorasExtraInferiores, h.Observacion.Codigo);
        }

        [Test]
        public void LosFiniquitosPaganLoQueCalculaLaLey()
        {
            Sociedad s = Base.Estado.Sociedad;
            int conIndemnizacion = 0, conTopeDeOnceAnios = 0;
            foreach (Finiquito f in s.Finiquitos)
            {
                HechosDespido d = f.Hechos.Despido;
                long ias = Despido.ProcedeIAS(d) ? Despido.IasQueCorresponde(d) : 0;
                Assert.AreEqual(ias, f.Hechos.IasDeclarada);
                Assert.AreEqual(Despido.SustitutivaAviso(d), f.Hechos.AvisoDeclarado);
                Assert.AreEqual(Despido.TotalIndemnizaciones(Base.Estado.Escenario.Parametros.LecturaRecargo, d), f.Total);
                Assert.LessOrEqual(Despido.BaseCalculo(d), 90 * d.ValorUF);
                Assert.LessOrEqual(Despido.IasLegal(d), 11 * Despido.BaseCalculo(d));
                if (f.Total > 0) conIndemnizacion++;
                if (d.MesesServicio >= 127 && ias > 0) conTopeDeOnceAnios++;
                Assert.IsFalse(s.Contratos[f.ContratoId].Vigente);
            }
            Assert.Greater(conIndemnizacion, 10, "la corrida debe ejercitar las indemnizaciones");
            Assert.Greater(conTopeDeOnceAnios, 0, "la corrida debe ejercitar el tope de 11 años");
        }

        [Test]
        public void LosContratosAPlazoFijoRespetanSuDuracionMaxima()
        {
            Sociedad s = Base.Estado.Sociedad;
            int plazoFijo = 0;
            foreach (Contrato c in s.Contratos)
            {
                if (c.MesesPlazo == 0) continue;
                plazoFijo++;
                Assert.IsTrue(PlazoFijo.DuracionValida(c.MesesPlazo, s.Habitantes[c.HabitanteId].Profesional));
                if (c.Tipo == TipoContrato.PlazoFijo) Assert.Less(c.Renovaciones, 2);
            }
            Assert.Greater(plazoFijo, 50);
        }

        [Test]
        public void LosEscenariosCoincidenHastaLaReformaYDivergenDespues()
        {
            IReadOnlyList<EstadisticasMes> a = Base.Estado.Sociedad.Meses;
            IReadOnlyList<EstadisticasMes> b = Alternativo.Estado.Sociedad.Meses;
            for (int i = 0; i < 6; i++) // enero a junio de 2028: la reforma rige desde el 1 de julio
            {
                Assert.AreEqual(a[i].JornadaMaxima, b[i].JornadaMaxima);
                Assert.AreEqual(a[i].Empleados, b[i].Empleados);
                Assert.AreEqual(a[i].MasaImponible, b[i].MasaImponible);
                Assert.AreEqual(a[i].Impuestos, b[i].Impuestos);
                Assert.AreEqual(a[i].Indemnizaciones, b[i].Indemnizaciones);
                Assert.AreEqual(a[i].SaldoEmpresas, b[i].SaldoEmpresas);
            }
            Assert.AreEqual(42, a[0].JornadaMaxima);
            Assert.AreEqual(40, a[4].JornadaMaxima);  // Ley 21.561: 40 horas desde el 26-4-2028
            Assert.AreEqual(40, a[6].JornadaMaxima);
            Assert.AreEqual(36, b[6].JornadaMaxima);
            Assert.Greater(b[6].PagoHorasExtra, a[6].PagoHorasExtra);
        }

        [Test]
        public void LasIntervencionesQuedanEnElRegistroYSonReproducibles()
        {
            Simulacion Intervenida()
            {
                Simulacion sim = Corrida.Crear(CatalogoEscenarios.Chile2028(), 2028UL);
                sim.Avanzar(40);
                sim.Intervenir("ProbDespidoNecesidadesPorMil", 60);
                sim.Avanzar(80);
                return sim;
            }

            Simulacion a = Intervenida();
            Simulacion b = Intervenida();
            Simulacion sinIntervenir = Correr(CatalogoEscenarios.Chile2028(), 2028UL, 120);
            Assert.AreEqual(a.Estado.Registro.Huella, b.Estado.Registro.Huella);
            Assert.AreNotEqual(a.Estado.Registro.Huella, sinIntervenir.Estado.Registro.Huella);
            bool registrada = false;
            foreach (var evento in a.Estado.Registro.Eventos)
                if (evento.Tipo == Simulacion.EventoIntervencion && evento.Tick == 40 && evento.Datos[0] == 60) registrada = true;
            Assert.IsTrue(registrada);
        }

        [Test]
        public void UnPaqueteDeOtraJurisdiccionNoEntraAlEscenario()
        {
            Escenario cl = CatalogoEscenarios.Chile2028();
            Assert.Throws<System.ArgumentException>(() =>
                new Escenario("mezcla", "AR", cl.FechaInicio, cl.Parametros, cl.Paquetes, cl.Feriados));
        }
    }
}
