using System;
using MuadDib.Motor.Legal;
using MuadDib.Motor.Tiempo;
using NUnit.Framework;

// Tests diferenciales de la capa legal contra leyes-chile-lean (commit 81faf61).
//
// Mientras no existan vectores exportados por Lean, cada caso reproduce un `example`
// (valor exacto demostrado con `decide`) o un `theorem` (propiedad demostrada para todo
// valor, que aquí se comprueba por barrido de un rango). El comentario de cada caso
// nombra el archivo .lean y la declaración de la que sale.
namespace MuadDib.Motor.Tests
{
    /// <summary>LeyesChile/Trabajo/Remuneraciones.lean</summary>
    public class RemuneracionesTests
    {
        [Test]
        public void SueldoMinimoProporcional_Ejemplos()
        {
            // example : sueldoRespetaMinimo 250000 500000 21 42 = true
            Assert.IsTrue(Remuneraciones.SueldoRespetaMinimo(250000, 500000, 21, 42));
            // example : sueldoRespetaMinimo 249999 500000 21 42 = false
            Assert.IsFalse(Remuneraciones.SueldoRespetaMinimo(249999, 500000, 21, 42));
        }

        [Test]
        public void Gratificacion_Tope()
        {
            // theorem gratificacion_tope : gratificacionArt50 r m ≤ m * 475 / 100
            foreach (long m in new long[] { 0, 1, 99, 500000, 529000 })
                for (long r = 0; r <= 20 * m + 100; r += Math.Max(1, m / 37))
                    Assert.LessOrEqual(Remuneraciones.GratificacionArt50(r, m), m * 475 / 100);
        }

        [Test]
        public void Gratificacion_Satura()
        {
            // theorem gratificacion_satura : 19 * m ≤ r → gratificacionArt50 r m = m * 475 / 100
            foreach (long m in new long[] { 0, 1, 7, 500000, 529000 })
                foreach (long extra in new long[] { 0, 1, 1000, 100000000 })
                    Assert.AreEqual(m * 475 / 100, Remuneraciones.GratificacionArt50(19 * m + extra, m));
        }

        [Test]
        public void Gratificacion_BajoElTopeEsElVeinticincoPorCiento()
        {
            // def gratificacionArt50: rama `remAnual * 25 / 100`.
            // Ingreso mínimo de $500.000: tope $2.375.000. Un año a $600.000 mensuales → $1.800.000.
            Assert.AreEqual(1800000, Remuneraciones.GratificacionArt50(12 * 600000, 500000));
            // Un año a $800.000 mensuales supera 19 ingresos mínimos: tope.
            Assert.AreEqual(2375000, Remuneraciones.GratificacionArt50(12 * 800000, 500000));
        }

        [Test]
        public void NoAdmiteNegativos()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Remuneraciones.GratificacionArt50(-1, 500000));
            Assert.Throws<ArgumentOutOfRangeException>(() => Remuneraciones.SueldoRespetaMinimo(-1, 500000, 21, 42));
        }
    }

    /// <summary>LeyesChile/Trabajo/Jornada.lean</summary>
    public class JornadaTests
    {
        [Test]
        public void JornadaMaximaSemanal_Ejemplos()
        {
            // example : jornadaMaximaSemanal ⟨2024, 4, 25⟩ = 45 … ⟨2028, 4, 26⟩ = 40
            Assert.AreEqual(45, Jornada.JornadaMaximaSemanal(new Fecha(2024, 4, 25)));
            Assert.AreEqual(44, Jornada.JornadaMaximaSemanal(new Fecha(2024, 4, 26)));
            Assert.AreEqual(44, Jornada.JornadaMaximaSemanal(new Fecha(2026, 4, 25)));
            Assert.AreEqual(42, Jornada.JornadaMaximaSemanal(new Fecha(2026, 4, 26)));
            Assert.AreEqual(42, Jornada.JornadaMaximaSemanal(new Fecha(2026, 12, 21)));
            Assert.AreEqual(40, Jornada.JornadaMaximaSemanal(new Fecha(2028, 4, 26)));
        }
    }

    /// <summary>LeyesChile/Trabajo/HorasExtra.lean</summary>
    public class HorasExtraTests
    {
        [Test]
        public void PagoConRecargoDelCincuentaPorCiento()
        {
            // def pagoHorasExtra valorHora minutos := valorHora * minutos * 3 / (2 * 60)
            Assert.AreEqual(15000, HorasExtra.PagoHorasExtra(10000, 60));   // 1 hora = 1,5 horas
            Assert.AreEqual(30000, HorasExtra.PagoHorasExtra(10000, 120));  // máximo diario
            Assert.AreEqual(0, HorasExtra.PagoHorasExtra(10000, 0));
            Assert.AreEqual(2, HorasExtra.PagoHorasExtra(100, 1));          // 2,5 truncado, como Nat
            // def extraDiariaMax := 2 * 60
            Assert.AreEqual(120, HorasExtra.ExtraDiariaMax);
        }
    }

    /// <summary>LeyesChile/Renta/SegundaCategoria.lean</summary>
    public class SegundaCategoriaTests
    {
        [Test]
        public void Impuesto_Ejemplos()
        {
            // example : impuesto 200 = 2600
            Assert.AreEqual(2600, SegundaCategoria.Impuesto(200));
            // example : impuesto 1000 = 40 * 165 + 80 * 200 + 135 * 200 + 230 * 200 + 304 * 100
            Assert.AreEqual(40 * 165 + 80 * 200 + 135 * 200 + 230 * 200 + 304 * 100, SegundaCategoria.Impuesto(1000));
        }

        [Test]
        public void Impuesto_ExentoHastaTreceCommaCincoUtm()
        {
            // def impuesto: todos los tramos valen 0 con x ≤ 135 (resta truncada de Nat).
            for (long x = 0; x <= 135; x++) Assert.AreEqual(0, SegundaCategoria.Impuesto(x));
            Assert.AreEqual(40, SegundaCategoria.Impuesto(136));
        }

        [Test]
        public void Impuesto_MenorQueLaRenta_Y_LiquidoMonotono()
        {
            // theorem impuesto_menor_que_renta : impuesto x ≤ 1000 * x
            // theorem liquido_monotono : x ≤ y → liquido x ≤ liquido y
            long anterior = 0;
            for (long x = 0; x <= 5000; x++)
            {
                Assert.LessOrEqual(SegundaCategoria.Impuesto(x), 1000 * x);
                long liquido = SegundaCategoria.Liquido(x);
                Assert.GreaterOrEqual(liquido, anterior, "renta " + x);
                anterior = liquido;
            }
        }

        [Test]
        public void ObrerosAgricolas()
        {
            // theorem agricola_paga_mas_si_gana_poco
            Assert.AreEqual(0, SegundaCategoria.Impuesto(135));
            Assert.Greater(SegundaCategoria.ImpuestoAgricola(135), 0);
            Assert.Less(SegundaCategoria.Impuesto(300), SegundaCategoria.ImpuestoAgricola(300));
            Assert.Less(SegundaCategoria.Impuesto(308), SegundaCategoria.ImpuestoAgricola(308));
            // theorem agricola_paga_menos_si_gana_mucho
            for (long x = 309; x <= 5000; x++)
                Assert.Less(SegundaCategoria.ImpuestoAgricola(x), SegundaCategoria.Impuesto(x), "renta " + x);
        }
    }

    /// <summary>LeyesChile/Trabajo/Feriado.lean</summary>
    public class FeriadoTests
    {
        [Test]
        public void DiasFeriado_Ejemplos()
        {
            // example : diasFeriado 12 ⟨13 * 12, 0, false⟩ = 16
            Assert.AreEqual(16, Feriado.DiasFeriado(12, 13 * 12, 0, false));
            // example : diasFeriado 12 ⟨3 * 12, 15, false⟩ = 16
            Assert.AreEqual(16, Feriado.DiasFeriado(12, 3 * 12, 15, false));
            // example : diasFeriado 12 ⟨9 * 12, 0, false⟩ = 15
            Assert.AreEqual(15, Feriado.DiasFeriado(12, 9 * 12, 0, false));
            // example : diasFeriado 12 ⟨22 * 12, 0, true⟩ = 24
            Assert.AreEqual(24, Feriado.DiasFeriado(12, 22 * 12, 0, true));
            // example : diasFeriado 12 ⟨12, 0, false⟩ = 0
            Assert.AreEqual(0, Feriado.DiasFeriado(12, 12, 0, false));
            // example : diasFeriado 11 ⟨12, 0, false⟩ = 15
            Assert.AreEqual(15, Feriado.DiasFeriado(11, 12, 0, false));
        }

        [Test]
        public void DiasProgresivos_Teoremas()
        {
            for (long ant = 0; ant <= 25; ant++)
            {
                for (long act = 0; act <= 45; act++)
                {
                    long dias = Feriado.DiasProgresivos(ant, act);
                    // theorem sin_progresivo_bajo_diez
                    if (Feriado.Tope10(ant) + act < 10) Assert.AreEqual(0, dias);
                    // theorem progresivo_monotono
                    Assert.LessOrEqual(dias, Feriado.DiasProgresivos(ant, act + 1));
                    // theorem anteriores_sobre_tope
                    if (ant >= 10) Assert.AreEqual(Feriado.DiasProgresivos(10, act), dias);
                    // theorem tres_anios_un_dia
                    if (Feriado.Tope10(ant) + act >= 10) Assert.AreEqual(dias + 1, Feriado.DiasProgresivos(ant, act + 3));
                    // theorem progresivo_acotado
                    Assert.LessOrEqual(dias, act / 3);
                }
            }
        }

        [Test]
        public void PisoDeQuinceDias()
        {
            // theorem piso_quince : tieneDerecho u t → 15 ≤ diasFeriado u t
            for (long meses = 13; meses <= 480; meses++)
                Assert.GreaterOrEqual(Feriado.DiasFeriado(12, meses, 0, false), 15);
        }
    }

    /// <summary>LeyesChile/Trabajo/Despido.lean</summary>
    public class DespidoTests
    {
        /// <summary>def ejemploA, con los campos que los ejemplos de Lean modifican.</summary>
        private static HechosDespido EjemploA(
            long mesesServicio = 15 * 12 + 8, long remuneracion = 2000000, int anioIngreso = 2010,
            long iasPactada = 0, Causal? causal = null)
        {
            return new HechosDespido(
                causal ?? Causal.NecesidadesEmpresa, mesesServicio, remuneracion, 40000,
                new Fecha(anioIngreso, anioIngreso == 2010 ? 3 : 1, 1), iasPactada,
                conAvisoPrevio: false, declaradoInjustificado: true, sinMotivoPlausible: false);
        }

        [Test]
        public void EjemploA_TopeDeOnceAnios()
        {
            HechosDespido d = EjemploA();
            // example : iasLegal ejemploA = 22000000
            Assert.AreEqual(22000000, Despido.IasLegal(d));
            // example : recargo .soloLegal ejemploA = 6600000
            Assert.AreEqual(6600000, Despido.Recargo(LecturaRecargo.SoloLegal, d));
            // example : totalIndemnizaciones .soloLegal ejemploA = 30600000
            Assert.AreEqual(30600000, Despido.TotalIndemnizaciones(LecturaRecargo.SoloLegal, d));
        }

        [Test]
        public void IngresoAnteriorA1981_SinTope()
        {
            // example : iasLegal { ejemploA with fechaIngreso := ⟨1980, 1, 1⟩ } = 32000000
            Assert.AreEqual(32000000, Despido.IasLegal(EjemploA(anioIngreso: 1980)));
        }

        [Test]
        public void TopeDeNoventaUF()
        {
            // example : baseCalculo { ejemploA with remuneracion := 5000000 } = 3600000
            Assert.AreEqual(3600000, Despido.BaseCalculo(EjemploA(remuneracion: 5000000)));
            // theorem base_tope_90UF
            foreach (long rem in new long[] { 0, 1, 3599999, 3600000, 3600001, 90000000 })
                Assert.LessOrEqual(Despido.BaseCalculo(EjemploA(remuneracion: rem)), 90 * 40000);
        }

        [Test]
        public void EjemploPactada_LasDosLecturasDelRecargoDifieren()
        {
            HechosDespido d = EjemploA(iasPactada: 30000000);
            // example : recargo .soloLegal ejemploPactada = 6600000
            Assert.AreEqual(6600000, Despido.Recargo(LecturaRecargo.SoloLegal, d));
            // example : recargo .sobreLaQueCorresponda ejemploPactada = 9000000
            Assert.AreEqual(9000000, Despido.Recargo(LecturaRecargo.SobreLaQueCorresponda, d));
        }

        [Test]
        public void MenosDeUnAnio_SoloSustitutivaDelAviso()
        {
            // example : totalIndemnizaciones .sobreLaQueCorresponda
            //   { ejemploA with mesesServicio := 11, causal := .sinCausal } = 2000000
            HechosDespido d = EjemploA(mesesServicio: 11, causal: Causal.SinCausal);
            Assert.AreEqual(2000000, Despido.TotalIndemnizaciones(LecturaRecargo.SobreLaQueCorresponda, d));
            // theorem sin_recargo_bajo_un_anio
            for (long meses = 0; meses < 12; meses++)
            {
                HechosDespido corto = EjemploA(mesesServicio: meses, causal: Causal.Art160(1), iasPactada: 5000000);
                Assert.AreEqual(0, Despido.Recargo(LecturaRecargo.SoloLegal, corto));
                Assert.AreEqual(0, Despido.Recargo(LecturaRecargo.SobreLaQueCorresponda, corto));
            }
        }

        [Test]
        public void AniosComputables_FraccionSuperiorASeisMeses()
        {
            long anterior = 0;
            for (long a = 0; a <= 40; a++)
            {
                // theorem fraccion_seis_meses_no_cuenta
                Assert.AreEqual(a, Despido.AniosComputables(12 * a + 6));
                // theorem fraccion_siete_meses_cuenta
                Assert.AreEqual(a + 1, Despido.AniosComputables(12 * a + 7));
            }
            // theorem aniosComputables_monotono
            for (long m = 0; m <= 500; m++)
            {
                long anios = Despido.AniosComputables(m);
                Assert.GreaterOrEqual(anios, anterior);
                anterior = anios;
            }
        }

        [Test]
        public void IasLegal_TopeYSaturacion()
        {
            for (long meses = 0; meses <= 400; meses++)
            {
                HechosDespido d = EjemploA(mesesServicio: meses);
                long legal = Despido.IasLegal(d);
                // theorem ias_legal_tope
                Assert.LessOrEqual(legal, 11 * Despido.BaseCalculo(d));
                // theorem ias_legal_satura : 127 ≤ mesesServicio → iasLegal = 11 * baseCalculo
                if (meses >= 127) Assert.AreEqual(11 * Despido.BaseCalculo(d), legal);
                // theorem ias_corresponde_ge_legal
                Assert.LessOrEqual(legal, Despido.IasQueCorresponde(EjemploA(mesesServicio: meses, iasPactada: 7000000)));
            }
        }

        [Test]
        public void EscalaDeRecargos()
        {
            // theorem escala_recargos
            Assert.AreEqual(30, Despido.PorcentajeRecargo(Causal.NecesidadesEmpresa, false));
            Assert.AreEqual(30, Despido.PorcentajeRecargo(Causal.Desahucio, false));
            Assert.AreEqual(50, Despido.PorcentajeRecargo(Causal.SinCausal, false));
            Assert.AreEqual(50, Despido.PorcentajeRecargo(Causal.Art159(4), true));
            Assert.AreEqual(80, Despido.PorcentajeRecargo(Causal.Art160(3), false));
            Assert.AreEqual(80, Despido.PorcentajeRecargo(Causal.Art160(3), true));
            Assert.AreEqual(80, Despido.PorcentajeRecargo(Causal.Art160(1), false));
            Assert.AreEqual(100, Despido.PorcentajeRecargo(Causal.Art160(1), true));
            Assert.AreEqual(100, Despido.PorcentajeRecargo(Causal.Art160(5), true));
            Assert.AreEqual(100, Despido.PorcentajeRecargo(Causal.Art160(6), true));
        }

        [Test]
        public void SinArt161NiDeclaracionJudicial_NoHayIndemnizacion()
        {
            // def procedeIAS: causal del art. 161 o despido declarado injustificado.
            var d = new HechosDespido(Causal.Art160(3), 15 * 12 + 8, 2000000, 40000, new Fecha(2010, 3, 1), 0,
                conAvisoPrevio: false, declaradoInjustificado: false, sinMotivoPlausible: false);
            Assert.IsFalse(Despido.ProcedeIAS(d));
            Assert.AreEqual(0, Despido.TotalIndemnizaciones(LecturaRecargo.SoloLegal, d));

            // Necesidades de la empresa con aviso previo y sin juicio: solo los años de servicio.
            var conAviso = new HechosDespido(Causal.NecesidadesEmpresa, 15 * 12 + 8, 2000000, 40000, new Fecha(2010, 3, 1), 0,
                conAvisoPrevio: true, declaradoInjustificado: false, sinMotivoPlausible: false);
            Assert.AreEqual(22000000, Despido.TotalIndemnizaciones(LecturaRecargo.SoloLegal, conAviso));
        }
    }
}
