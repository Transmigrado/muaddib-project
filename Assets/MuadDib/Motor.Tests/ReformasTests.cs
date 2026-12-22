using MuadDib.Motor.Dominio;
using MuadDib.Motor.Escenarios;
using MuadDib.Motor.Legal;
using MuadDib.Motor.Nucleo;
using MuadDib.Motor.Reglas;
using MuadDib.Motor.Tiempo;
using NUnit.Framework;

namespace MuadDib.Motor.Tests
{
    /// <summary>Escenarios de reforma y reajustes por inflación.</summary>
    public class ReformasTests
    {
        private static Simulacion Correr(string nombre, int dias)
        {
            Simulacion sim = Corrida.Crear(CatalogoEscenarios.PorNombre(nombre), 2028UL);
            sim.Avanzar(dias);
            return sim;
        }

        [Test]
        public void TodosLosEscenariosCoincidenHastaQueRigeSuReforma()
        {
            ulong huella = Correr(CatalogoEscenarios.Base, 170).Estado.Huella();
            foreach (string nombre in CatalogoEscenarios.Nombres)
            {
                Assert.IsNotEmpty(CatalogoEscenarios.Titulo(nombre));
                Assert.AreEqual(huella, Correr(nombre, 170).Estado.Huella(), nombre);
            }
        }

        [Test]
        public void ConElTopeVigenteLaVarianteCoincideConLaLey()
        {
            foreach (long meses in new long[] { 0, 11, 12, 18, 19, 131, 132, 139, 140, 240, 400 })
                foreach (long sueldo in new long[] { 560000, 2000000, 5000000 })
                {
                    var d = new HechosDespido(Causal.NecesidadesEmpresa, meses, sueldo, 41000, new Fecha(2000, 1, 1), 0, false, false, false);
                    Assert.AreEqual(Despido.IasLegal(d), Despido.IasConTopeDeAnios(d, 11), meses + " meses");
                    Assert.GreaterOrEqual(Despido.IasConTopeDeAnios(d, 0), Despido.IasLegal(d));
                }
            // 20 años a $1.000.000: la ley paga 11; sin tope, los 20. La base sigue topada en 90 UF.
            var largo = new HechosDespido(Causal.NecesidadesEmpresa, 240, 1000000, 41000, new Fecha(2008, 1, 1), 0, false, false, false);
            Assert.AreEqual(11000000, Despido.IasLegal(largo));
            Assert.AreEqual(20000000, Despido.IasConTopeDeAnios(largo, 0));
            var alto = new HechosDespido(Causal.NecesidadesEmpresa, 240, 5000000, 41000, new Fecha(2008, 1, 1), 0, false, false, false);
            Assert.AreEqual(20L * 90 * 41000, Despido.IasConTopeDeAnios(alto, 0));
        }

        [Test]
        public void SinTopeDeAniosLosFiniquitosPaganTodosLosAnios()
        {
            Sociedad s = Correr(CatalogoEscenarios.IndemnizacionSinTope, 1096).Estado.Sociedad;
            var reforma = new Fecha(2028, 7, 1);
            int sobreLaLey = 0;
            foreach (Finiquito f in s.Finiquitos)
            {
                HechosDespido d = f.Hechos.Despido;
                long legal = Despido.ProcedeIAS(d) ? Despido.IasQueCorresponde(d) : 0;
                Assert.GreaterOrEqual(f.Hechos.IasDeclarada, legal);
                if (f.Hechos.FechaSeparacion < reforma) Assert.AreEqual(legal, f.Hechos.IasDeclarada);
                else if (Despido.ProcedeIAS(d)) Assert.AreEqual(Despido.IasConTopeDeAnios(d, 0), f.Hechos.IasDeclarada);
                if (f.Hechos.IasDeclarada > legal) sobreLaLey++;
            }
            Assert.Greater(sobreLaLey, 0, "ningún despido con más de 11 años en tres años de corrida");
            foreach (Hallazgo h in s.Hallazgos) Assert.AreNotEqual(CodigoObservacion.IasInferiorALaLegal, h.Observacion.Codigo);
        }

        [Test]
        public void ElIngresoMinimoSubeYLosSueldosSeAdecuan()
        {
            Simulacion sim = Correr(CatalogoEscenarios.Minimo700, 400);
            Sociedad s = sim.Estado.Sociedad;
            Assert.GreaterOrEqual(sim.Estado.Escenario.Parametros.IngresoMinimo, 700000);
            int despues = 0;
            foreach (Liquidacion l in s.Liquidaciones)
            {
                bool rige = l.Anio > 2028 || l.Mes >= 7;
                Assert.AreEqual(rige, l.Hechos.IngresoMinimo >= 700000, l.Anio + "-" + l.Mes);
                Assert.IsTrue(Remuneraciones.SueldoRespetaMinimo(l.Hechos.SueldoBase, l.Hechos.IngresoMinimo, l.Hechos.JornadaSemanal, l.Hechos.JornadaMaxima));
                if (rige) despues++;
            }
            Assert.Greater(despues, 1000);
            foreach (Hallazgo h in s.Hallazgos) Assert.AreNotEqual(CodigoObservacion.SueldoBajoElMinimo, h.Observacion.Codigo);
        }

        [Test]
        public void ElReajusteAnualSigueALaInflacion()
        {
            // Con las 36 horas los precios suben durante 2028: en enero de 2029 hay reajuste.
            Simulacion sim = Correr(CatalogoEscenarios.Jornada36, 370);
            Sociedad s = sim.Estado.Sociedad;
            ParametrosEscenario p = sim.Estado.Escenario.Parametros;
            long indice = s.Meses[11].IndicePrecios;
            Assert.Greater(indice, 1000);
            Assert.AreEqual(560000 + 560000 * (indice - 1000) / 1000, p.IngresoMinimo);
            Assert.AreEqual(41000 * indice / 1000, p.ValorUF);
            Assert.AreEqual(72000 * indice / 1000, p.ValorUTM);

            int reajustados = 0, conContrato = 0;
            foreach (Habitante h in s.Habitantes)
            {
                Contrato c = s.ContratoDe(h);
                foreach (Hito hito in s.HitosDe(h.Id))
                    if (hito.Tipo == TipoHito.SueldoReajustado)
                    {
                        reajustados++;
                        Assert.AreEqual(366, hito.Tick, "el reajuste es el 1 de enero de 2029");
                    }
                if (c != null && c.FechaInicio < new Fecha(2029, 1, 1)) conContrato++;
            }
            Assert.GreaterOrEqual(reajustados, conContrato);

            // Sin traspaso, nadie se reajusta.
            Simulacion sinTraspaso = Corrida.Crear(CatalogoEscenarios.Chile2028Jornada36(), 2028UL);
            sinTraspaso.Intervenir("ReajusteSueldosPorCien", 0);
            sinTraspaso.Avanzar(370);
            foreach (Habitante h in sinTraspaso.Estado.Sociedad.Habitantes)
                foreach (Hito hito in sinTraspaso.Estado.Sociedad.HitosDe(h.Id)) Assert.AreNotEqual(TipoHito.SueldoReajustado, hito.Tipo);
        }
    }
}
