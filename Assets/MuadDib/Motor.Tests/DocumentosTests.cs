using System.Collections.Generic;
using MuadDib.Motor.Legal;
using MuadDib.Motor.Tiempo;
using NUnit.Framework;

// Tests diferenciales de plazos y validadores de documentos contra leyes-chile-lean
// (commit 81faf61). Cada caso nombra el .lean y la declaración de la que sale.
namespace MuadDib.Motor.Tests
{
    /// <summary>LeyesChile/Nucleo/Plazos.lean y LeyesChile/Trabajo/Terminacion.lean</summary>
    public class PlazosTests
    {
        private static readonly int[] FeriadosEjemplo =
        {
            new Fecha(2026, 12, 25).DiaAbsoluto, new Fecha(2027, 1, 1).DiaAbsoluto
        };

        [Test]
        public void DiaCeroYDiaDeLaSemana()
        {
            // example : Fecha.dia0 ⟨2026, 12, 21⟩ = 20808
            Assert.AreEqual(20808, new Fecha(2026, 12, 21).DiaAbsoluto);
            // example : diaSemana (Fecha.dia0 ⟨2026, 12, 21⟩) = 0
            Assert.AreEqual(0, Plazos.DiaSemana(20808));
        }

        [Test]
        public void ElSabadoEsHabilSoloEnElCalendarioJudicial()
        {
            // example : esHabil .judicial [] (dia0 ⟨2027, 1, 2⟩) = true ∧ esHabil .administrativo [] … = false
            int sabado = new Fecha(2027, 1, 2).DiaAbsoluto;
            Assert.IsTrue(Plazos.EsHabil(Calendario.Judicial, new int[0], sabado));
            Assert.IsFalse(Plazos.EsHabil(Calendario.Administrativo, new int[0], sabado));
        }

        [Test]
        public void FiniquitoDosVencimientos()
        {
            // theorem finiquito_dos_vencimientos
            var separacion = new Fecha(2026, 12, 21);
            Assert.AreEqual(new Fecha(2027, 1, 4).DiaAbsoluto, Terminacion.VenceFiniquito(Calendario.Judicial, FeriadosEjemplo, separacion));
            Assert.AreEqual(new Fecha(2027, 1, 6).DiaAbsoluto, Terminacion.VenceFiniquito(Calendario.Administrativo, FeriadosEjemplo, separacion));
        }

        [Test]
        public void SumarHabilesNuncaAcorta()
        {
            // theorem sumarHabiles_ge : d + k ≤ sumarHabiles c fer d k
            for (int d = 20800; d < 20830; d++)
                for (int k = 0; k <= 15; k++)
                {
                    Assert.GreaterOrEqual(Plazos.SumarHabiles(Calendario.Judicial, FeriadosEjemplo, d, k), d + k);
                    Assert.GreaterOrEqual(Plazos.SumarHabiles(Calendario.Administrativo, FeriadosEjemplo, d, k), d + k);
                }
        }

        [Test]
        public void Fuero()
        {
            // theorem fuero_excluye_161
            Assert.IsFalse(Terminacion.AutorizablePorJuez(Causal.NecesidadesEmpresa));
            Assert.IsFalse(Terminacion.AutorizablePorJuez(Causal.Desahucio));
            // example : autorizablePorJuez (.art159 1) = false ∧ autorizablePorJuez (.art159 2) = false
            Assert.IsFalse(Terminacion.AutorizablePorJuez(Causal.Art159(1)));
            Assert.IsFalse(Terminacion.AutorizablePorJuez(Causal.Art159(2)));
            // def autorizablePorJuez: art. 159 n.º 4 y 5, y todo el art. 160
            Assert.IsTrue(Terminacion.AutorizablePorJuez(Causal.Art159(4)));
            Assert.IsTrue(Terminacion.AutorizablePorJuez(Causal.Art159(5)));
            Assert.IsTrue(Terminacion.AutorizablePorJuez(Causal.Art160(3)));
        }
    }

    /// <summary>LeyesChile/Trabajo/PlazoFijo.lean</summary>
    public class PlazoFijoTests
    {
        [Test]
        public void DuracionMaxima()
        {
            // example : Regla.resolver sistemaEspecialidad ejemplo18 = some true   (profesional, 18 meses)
            Assert.IsTrue(PlazoFijo.DuracionValida(18, true));
            // example : Regla.resolver sistemaEspecialidad ⟨18, false, 0, false⟩ = some false
            Assert.IsFalse(PlazoFijo.DuracionValida(18, false));
            // def reglaGeneral (≤ 12) y def reglaProfesional (≤ 24)
            Assert.IsTrue(PlazoFijo.DuracionValida(12, false));
            Assert.IsFalse(PlazoFijo.DuracionValida(13, false));
            Assert.IsTrue(PlazoFijo.DuracionValida(24, true));
            Assert.IsFalse(PlazoFijo.DuracionValida(25, true));
        }

        [Test]
        public void Transformacion()
        {
            // theorem segunda_renovacion
            for (int r = 2; r < 6; r++) Assert.AreEqual(Calificacion.Indefinido, PlazoFijo.Calificar(r, false));
            // theorem continuidad_tras_vencimiento
            Assert.AreEqual(Calificacion.Indefinido, PlazoFijo.Calificar(0, true));
            // def calificacion: en otro caso sigue a plazo fijo
            Assert.AreEqual(Calificacion.PlazoFijo, PlazoFijo.Calificar(0, false));
            Assert.AreEqual(Calificacion.PlazoFijo, PlazoFijo.Calificar(1, false));
        }
    }

    /// <summary>LeyesChile/Trabajo/Remuneraciones.lean (art. 58)</summary>
    public class DescuentosTests
    {
        [Test]
        public void Art58_Ejemplos()
        {
            // example : cumpleArt58 .literal 1000000 ⟨500000, 0, 0, 0⟩ = false
            Assert.IsFalse(Remuneraciones.CumpleArt58(LecturaTope45.Literal, 1000000, new Descuentos(500000, 0, 0, 0)));
            // example : cumpleArt58 .direccionDelTrabajo 1000000 ⟨500000, 0, 0, 0⟩ = true
            Assert.IsTrue(Remuneraciones.CumpleArt58(LecturaTope45.DireccionDelTrabajo, 1000000, new Descuentos(500000, 0, 0, 0)));
        }
    }

    /// <summary>LeyesChile/Documentos/Liquidacion.lean</summary>
    public class ValidadorLiquidacionTests
    {
        /// <summary>def liquidacionEjemplo</summary>
        private static HechosLiquidacion Ejemplo()
        {
            return new HechosLiquidacion
            {
                SueldoBase = 1200000, IngresoMinimo = 530000, JornadaSemanal = 42, JornadaMaxima = 42,
                MinutosExtra = 600, ValorUTM = 68000, GratificacionArt50 = true,
                PagoExtraDeclarado = 99990, GratificacionDeclarada = 209791, CotizacionesObligatorias = 260000,
                Descuentos = new Descuentos(260000, 0, 0, 50000), ImpuestoDeclarado = 13056
            };
        }

        [Test]
        public void EjemploCoherente()
        {
            // theorem Liquidacion.ejemplo_coherente : liquidacionEjemplo.observaciones = []
            CollectionAssert.IsEmpty(ValidadorLiquidacion.Observaciones(Ejemplo()));
        }

        [Test]
        public void EjemploConErrores()
        {
            // theorem Liquidacion.ejemplo_con_errores
            HechosLiquidacion l = Ejemplo();
            l.PagoExtraDeclarado = 80000;
            l.GratificacionDeclarada = 150000;
            l.Descuentos = new Descuentos(260000, 0, 0, 300000);
            l.ImpuestoDeclarado = 0;
            CollectionAssert.AreEqual(new List<Observacion>
            {
                new Observacion(CodigoObservacion.HorasExtraInferiores, 80000, 99990),
                new Observacion(CodigoObservacion.GratificacionInferior, 150000, 209791),
                new Observacion(CodigoObservacion.VoluntariosSobre15),
                new Observacion(CodigoObservacion.ImpuestoIncorrecto, 0, 10064)
            }, ValidadorLiquidacion.Observaciones(l));
        }

        [Test]
        public void EjemploTope45()
        {
            // theorem Liquidacion.ejemplo_tope45
            HechosLiquidacion l = Ejemplo();
            l.Descuentos = new Descuentos(500000, 0, 0, 200000);
            CollectionAssert.AreEqual(new List<Observacion> { new Observacion(CodigoObservacion.Tope45DependeDeLectura) },
                ValidadorLiquidacion.Observaciones(l));
        }

        [Test]
        public void EjemploBajoElMinimo()
        {
            // theorem Liquidacion.ejemplo_bajo_minimo : (…).head? = some (.sueldoBajoElMinimo 265000)
            HechosLiquidacion l = Ejemplo();
            l.SueldoBase = 250000;
            l.JornadaSemanal = 21;
            l.MinutosExtra = 0;
            l.PagoExtraDeclarado = 0;
            l.GratificacionArt50 = false;
            l.GratificacionDeclarada = 0;
            l.CotizacionesObligatorias = 0;
            l.Descuentos = new Descuentos(0, 0, 0, 0);
            l.ImpuestoDeclarado = 0;
            Assert.AreEqual(new Observacion(CodigoObservacion.SueldoBajoElMinimo, 265000), ValidadorLiquidacion.Observaciones(l)[0]);
        }
    }

    /// <summary>LeyesChile/Documentos/Finiquito.lean</summary>
    public class ValidadorFiniquitoTests
    {
        /// <summary>def despidoEjemplo, con la causal que se indique.</summary>
        private static HechosDespido DespidoEjemplo(Causal causal)
        {
            return new HechosDespido(causal, 15 * 12 + 8, 2000000, 40000, new Fecha(2010, 3, 1), 0,
                conAvisoPrevio: false, declaradoInjustificado: false, sinMotivoPlausible: false);
        }

        /// <summary>def finiquitoCorrecto</summary>
        private static HechosFiniquito Correcto()
        {
            return new HechosFiniquito
            {
                Despido = DespidoEjemplo(Causal.NecesidadesEmpresa), FechaSeparacion = new Fecha(2026, 12, 21),
                FechaOtorgamiento = new Fecha(2026, 12, 30),
                Feriados = new[] { new Fecha(2026, 12, 25).DiaAbsoluto, new Fecha(2027, 1, 1).DiaAbsoluto },
                TieneFuero = false, ConLicencia = false, CotizacionesImpagas = 0,
                IasDeclarada = 22000000, AvisoDeclarado = 2000000
            };
        }

        [Test]
        public void CorrectoSinObservaciones()
        {
            // theorem finiquito_correcto_sin_observaciones
            CollectionAssert.IsEmpty(ValidadorFiniquito.Observaciones(Correcto()));
        }

        [Test]
        public void ConErrores()
        {
            // theorem finiquito_con_errores
            HechosFiniquito f = Correcto();
            f.FechaOtorgamiento = new Fecha(2027, 1, 5);
            f.ConLicencia = true;
            f.CotizacionesImpagas = 350000;
            f.IasDeclarada = 20000000;
            f.AvisoDeclarado = 0;
            CollectionAssert.AreEqual(new List<Observacion>
            {
                new Observacion(CodigoObservacion.IasInferiorALaLegal, 20000000, 22000000),
                new Observacion(CodigoObservacion.AvisoInferiorAlDebido, 0, 2000000),
                new Observacion(CodigoObservacion.PlazoDependeDeLectura),
                new Observacion(CodigoObservacion.Causal161ConLicencia),
                new Observacion(CodigoObservacion.DespidoSinEfectoPorCotizaciones, 350000)
            }, ValidadorFiniquito.Observaciones(f));
        }

        [Test]
        public void OtrosEjemplos()
        {
            // example : observaciones { finiquitoCorrecto with fechaOtorgamiento := ⟨2027, 1, 8⟩ } = [.fueraDePlazoEnAmbasLecturas]
            HechosFiniquito tarde = Correcto();
            tarde.FechaOtorgamiento = new Fecha(2027, 1, 8);
            CollectionAssert.AreEqual(new List<Observacion> { new Observacion(CodigoObservacion.FueraDePlazoEnAmbasLecturas) },
                ValidadorFiniquito.Observaciones(tarde));

            // example : … causal := .art160 1, iasDeclarada := 0, avisoDeclarado := 0 } = []
            HechosFiniquito disciplinario = Correcto();
            disciplinario.Despido = DespidoEjemplo(Causal.Art160(1));
            disciplinario.IasDeclarada = 0;
            disciplinario.AvisoDeclarado = 0;
            CollectionAssert.IsEmpty(ValidadorFiniquito.Observaciones(disciplinario));

            // example : observaciones { finiquitoCorrecto with tieneFuero := true } = [.fueroSinCausalAutorizable]
            HechosFiniquito conFuero = Correcto();
            conFuero.TieneFuero = true;
            CollectionAssert.AreEqual(new List<Observacion> { new Observacion(CodigoObservacion.FueroSinCausalAutorizable) },
                ValidadorFiniquito.Observaciones(conFuero));
        }
    }
}
