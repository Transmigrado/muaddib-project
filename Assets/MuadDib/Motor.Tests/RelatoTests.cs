using System.Collections.Generic;
using MuadDib.Motor.Dominio;
using MuadDib.Motor.Escenarios;
using MuadDib.Motor.Legal;
using MuadDib.Motor.Nucleo;
using MuadDib.Motor.Relato;
using MuadDib.Motor.Tiempo;
using NUnit.Framework;

namespace MuadDib.Motor.Tests
{
    /// <summary>La vida de cada persona: identidad, historia, vacaciones y explicaciones.</summary>
    public class RelatoTests
    {
        private static Simulacion Correr(int dias)
        {
            Simulacion sim = Corrida.Crear(CatalogoEscenarios.Chile2028Jornada36(), 2028UL);
            sim.Avanzar(dias);
            return sim;
        }

        [Test]
        public void CadaHabitanteTieneNombreYEdadDeTrabajar()
        {
            EstadoMundo e = Correr(0).Estado;
            foreach (Habitante h in e.Sociedad.Habitantes)
            {
                Assert.IsNotEmpty(h.Nombre);
                Assert.That(Explicador.Edad(h, e.Fecha), Is.InRange(18, 80));
                Contrato c = e.Sociedad.ContratoDe(h);
                if (c != null) Assert.GreaterOrEqual(h.FechaNacimiento.MesesCompletosHasta(c.FechaInicio), 12 * 18, "empezó a trabajar antes de los 18");
            }
            foreach (Empresa em in e.Sociedad.Empresas) Assert.IsNotEmpty(em.Nombre);
        }

        [Test]
        public void LaHistoriaDeCadaPersonaCalzaConSusDocumentos()
        {
            Sociedad s = Correr(731).Estado.Sociedad;
            int terminos = 0, celebrados = 0, hallazgos = 0;
            foreach (Habitante h in s.Habitantes)
            {
                foreach (Hito hito in s.HitosDe(h.Id))
                {
                    switch (hito.Tipo)
                    {
                        case TipoHito.ContratoCelebrado:
                            Assert.AreEqual(h.Id, s.Contratos[(int)hito.A].HabitanteId);
                            celebrados++;
                            break;
                        case TipoHito.ContratoTerminado:
                            Assert.AreEqual(h.Id, s.Finiquitos[(int)hito.A].HabitanteId);
                            terminos++;
                            break;
                        case TipoHito.Hallazgo:
                            hallazgos++;
                            break;
                    }
                }
            }
            Assert.AreEqual(s.Contratos.Count, celebrados);
            Assert.AreEqual(s.Finiquitos.Count, terminos);
            Assert.AreEqual(s.Hallazgos.Count, hallazgos);
        }

        [Test]
        public void ElFeriadoSigueLosArticulos67Y68()
        {
            Simulacion sim = Correr(731);
            Sociedad s = sim.Estado.Sociedad;
            Fecha inicio = sim.Estado.FechaInicio;
            int feriados = 0;
            foreach (Habitante h in s.Habitantes)
            {
                var anios = new HashSet<int>();
                int contrato = -1;
                foreach (Hito hito in s.HitosDe(h.Id))
                {
                    if (hito.Tipo == TipoHito.ContratoCelebrado) contrato = (int)hito.A;
                    if (hito.Tipo != TipoHito.Feriado) continue;
                    feriados++;
                    Contrato c = s.Contratos[contrato];
                    // Se concede el primer día de un mes, hasta 14 días antes de empezar.
                    Fecha desde = inicio.SumarDias(hito.Tick);
                    long meses = c.FechaInicio.MesesCompletosHasta(desde);
                    Assert.Greater(meses, 12, "feriado sin más de un año de servicio");
                    Assert.GreaterOrEqual(hito.A, 15);
                    Assert.AreEqual(15 + hito.B, hito.A);
                    Assert.LessOrEqual(hito.B, Feriado.DiasProgresivos(0, meses / 12));
                    Assert.IsTrue(anios.Add(desde.Anio) || desde.Mes == 1, "dos feriados el mismo año");
                }
            }
            Assert.Greater(feriados, 400);
        }

        [Test]
        public void QuienEstaDeFeriadoTerminaDeTomarlo()
        {
            Simulacion sim = Correr(40);
            Sociedad s = sim.Estado.Sociedad;
            int deFeriado = 0;
            foreach (Habitante h in s.Habitantes) if (s.DeFeriado(h, sim.Estado.Tick)) deFeriado++;
            Assert.Greater(deFeriado, 20, "en febrero hay gente de vacaciones");
            sim.Avanzar(60);
            foreach (Contrato c in s.Contratos)
                if (c.Vigente && c.FeriadoAnio == 2028 && c.FeriadoDesdeTick < 40) Assert.AreEqual(0, c.FeriadoDiasRestantes);
        }

        [Test]
        public void LaExplicacionDeUnaLiquidacionCuadraConSusMontos()
        {
            Simulacion sim = Correr(120);
            Sociedad s = sim.Estado.Sociedad;
            var lineas = new List<string>();
            foreach (Liquidacion l in s.Liquidaciones)
            {
                lineas.Clear();
                Explicador.Liquidacion(s, sim.Estado.Escenario.Parametros, l, lineas);
                Assert.AreEqual(l.Imponible - l.Hechos.CotizacionesObligatorias - l.Hechos.ImpuestoDeclarado, l.Liquido);
                StringAssert.Contains(Explicador.Pesos(l.Liquido), lineas[lineas.Count - 2]);
                StringAssert.StartsWith("Auditor:", lineas[lineas.Count - 1]);
            }
            Assert.AreEqual("$1.234.567", Explicador.Pesos(1234567));
            Assert.AreEqual("$0", Explicador.Pesos(0));
            Assert.AreEqual("$999", Explicador.Pesos(999));
        }

        [Test]
        public void TodosLosFiniquitosYHitosSePuedenExplicar()
        {
            Simulacion sim = Correr(731);
            Sociedad s = sim.Estado.Sociedad;
            var lineas = new List<string>();
            foreach (Finiquito f in s.Finiquitos)
            {
                lineas.Clear();
                Explicador.Finiquito(s, f, lineas);
                Assert.GreaterOrEqual(lineas.Count, 6);
            }
            foreach (Habitante h in s.Habitantes)
            {
                lineas.Clear();
                Explicador.Persona(s, sim.Estado.FechaInicio, sim.Estado.Fecha, h, lineas);
                StringAssert.StartsWith(h.Nombre, lineas[0]);
            }
            foreach (CodigoObservacion codigo in System.Enum.GetValues(typeof(CodigoObservacion)))
                StringAssert.DoesNotContain(codigo.ToString(), Explicador.Observacion(new Observacion(codigo, 1, 2)));
        }
    }
}
