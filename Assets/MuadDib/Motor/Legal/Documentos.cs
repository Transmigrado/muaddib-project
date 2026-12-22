using System;
using System.Collections.Generic;
using System.Globalization;
using MuadDib.Motor.Tiempo;

namespace MuadDib.Motor.Legal
{
    /// <summary>Problemas que detectan los validadores. Lean: <c>ObservacionLiquidacion</c> y <c>Observacion</c>.</summary>
    public enum CodigoObservacion
    {
        // Liquidación (LeyesChile/Documentos/Liquidacion.lean)
        SueldoBajoElMinimo,
        HorasExtraInferiores,
        GratificacionInferior,
        MutuosSobre30,
        VoluntariosSobre15,
        /// <summary>Excede el 45 % en ambas lecturas del art. 58.</summary>
        DescuentosSobre45,
        /// <summary>Excede el 45 % solo si se cuentan los descuentos obligatorios.</summary>
        Tope45DependeDeLectura,
        ImpuestoIncorrecto,
        // Finiquito (LeyesChile/Documentos/Finiquito.lean)
        IasInferiorALaLegal,
        AvisoInferiorAlDebido,
        FueraDePlazoEnAmbasLecturas,
        /// <summary>Dentro de plazo solo en una de las dos lecturas de "día hábil" (con o sin sábados).</summary>
        PlazoDependeDeLectura,
        Causal161ConLicencia,
        FueroSinCausalAutorizable,
        DespidoSinEfectoPorCotizaciones
    }

    /// <summary>Una observación con sus argumentos (declarado y debido, o un monto; 0 si no lleva).</summary>
    public readonly struct Observacion : IEquatable<Observacion>
    {
        public CodigoObservacion Codigo { get; }
        public long A { get; }
        public long B { get; }

        public Observacion(CodigoObservacion codigo, long a = 0, long b = 0)
        {
            Codigo = codigo;
            A = a;
            B = b;
        }

        public bool Equals(Observacion otra) => Codigo == otra.Codigo && A == otra.A && B == otra.B;
        public override bool Equals(object obj) => obj is Observacion otra && Equals(otra);
        public override int GetHashCode() => ((int)Codigo * 397) ^ A.GetHashCode() ^ (B.GetHashCode() * 31);

        public override string ToString()
        {
            return Codigo + "(" + A.ToString(CultureInfo.InvariantCulture) + "," + B.ToString(CultureInfo.InvariantCulture) + ")";
        }
    }

    /// <summary>Hechos y montos declarados de una liquidación mensual. Lean: <c>Liquidacion</c>.</summary>
    public sealed class HechosLiquidacion
    {
        public long SueldoBase { get; set; }
        public long IngresoMinimo { get; set; }
        /// <summary>Horas semanales pactadas.</summary>
        public long JornadaSemanal { get; set; }
        /// <summary>Horas de la jornada ordinaria máxima vigente.</summary>
        public long JornadaMaxima { get; set; }
        public long MinutosExtra { get; set; }
        public long ValorUTM { get; set; }
        /// <summary>¿Se paga gratificación mensual por el sistema del art. 50?</summary>
        public bool GratificacionArt50 { get; set; }
        // Montos declarados:
        public long PagoExtraDeclarado { get; set; }
        public long GratificacionDeclarada { get; set; }
        public long CotizacionesObligatorias { get; set; }
        public Descuentos Descuentos { get; set; }
        public long ImpuestoDeclarado { get; set; }

        public HechosLiquidacion Copia() => (HechosLiquidacion)MemberwiseClone();
    }

    /// <summary>
    /// Validador de liquidaciones de remuneraciones. Porte de
    /// LeyesChile/Documentos/Liquidacion.lean. No verifica cotizaciones previsionales
    /// ni que los hechos declarados sean ciertos.
    /// </summary>
    public static class ValidadorLiquidacion
    {
        /// <summary>Valor de la hora ordinaria (fórmula de la Dirección del Trabajo). Lean: <c>valorHora</c>.</summary>
        public static long ValorHora(long sueldo, long horasSemanales)
        {
            return Nat.Div(checked(sueldo * 28), checked(30 * 4 * horasSemanales));
        }

        /// <summary>Lean: <c>Liquidacion.extraDebido</c>.</summary>
        public static long ExtraDebido(HechosLiquidacion l)
        {
            return HorasExtra.PagoHorasExtra(ValorHora(l.SueldoBase, l.JornadaSemanal), l.MinutosExtra);
        }

        /// <summary>Total imponible del mes. Lean: <c>Liquidacion.imponible</c>.</summary>
        public static long Imponible(HechosLiquidacion l)
        {
            return checked(l.SueldoBase + l.PagoExtraDeclarado + l.GratificacionDeclarada);
        }

        /// <summary>Gratificación mensual mínima por el art. 50. Lean: <c>Liquidacion.gratificacionDebida</c>.</summary>
        public static long GratificacionDebida(HechosLiquidacion l)
        {
            return Nat.Min(checked((l.SueldoBase + l.PagoExtraDeclarado) * 25) / 100,
                           checked(l.IngresoMinimo * 475) / 100 / 12);
        }

        /// <summary>Impuesto esperado, en pesos. Lean: <c>Liquidacion.impuestoEsperado</c>.</summary>
        public static long ImpuestoEsperado(HechosLiquidacion l)
        {
            long baseTributable = Nat.Resta(Imponible(l), l.CotizacionesObligatorias);
            long decimas = Nat.Div(checked(baseTributable * 10), l.ValorUTM);
            return checked(SegundaCategoria.Impuesto(decimas) * l.ValorUTM) / 10000;
        }

        /// <summary>Lean: <c>distancia</c>.</summary>
        internal static long Distancia(long a, long b) => Nat.Resta(a, b) + Nat.Resta(b, a);

        /// <summary>Lista exacta de problemas detectados; vacía si la liquidación es coherente. Lean: <c>Liquidacion.observaciones</c>.</summary>
        public static List<Observacion> Observaciones(HechosLiquidacion l)
        {
            var obs = new List<Observacion>();
            long minimo = Nat.Div(checked(l.IngresoMinimo * l.JornadaSemanal), l.JornadaMaxima);
            Descuentos d = l.Descuentos;
            long rem = Imponible(l);

            if (!Remuneraciones.SueldoRespetaMinimo(l.SueldoBase, l.IngresoMinimo, l.JornadaSemanal, l.JornadaMaxima))
                obs.Add(new Observacion(CodigoObservacion.SueldoBajoElMinimo, minimo));
            long extraDebido = ExtraDebido(l);
            if (l.PagoExtraDeclarado < extraDebido)
                obs.Add(new Observacion(CodigoObservacion.HorasExtraInferiores, l.PagoExtraDeclarado, extraDebido));
            long gratificacionDebida = GratificacionDebida(l);
            if (l.GratificacionArt50 && l.GratificacionDeclarada < gratificacionDebida)
                obs.Add(new Observacion(CodigoObservacion.GratificacionInferior, l.GratificacionDeclarada, gratificacionDebida));
            if (checked(100 * d.MutuosEmpleador > 30 * rem))
                obs.Add(new Observacion(CodigoObservacion.MutuosSobre30));
            if (checked(100 * d.Voluntarios > 15 * rem))
                obs.Add(new Observacion(CodigoObservacion.VoluntariosSobre15));
            bool literal = checked(100 * Remuneraciones.SujetoAlTope(LecturaTope45.Literal, d) <= 45 * rem);
            bool dt = checked(100 * Remuneraciones.SujetoAlTope(LecturaTope45.DireccionDelTrabajo, d) <= 45 * rem);
            if (!dt) obs.Add(new Observacion(CodigoObservacion.DescuentosSobre45));
            else if (!literal) obs.Add(new Observacion(CodigoObservacion.Tope45DependeDeLectura));
            long impuestoEsperado = ImpuestoEsperado(l);
            if (Distancia(l.ImpuestoDeclarado, impuestoEsperado) > l.ValorUTM / 10)
                obs.Add(new Observacion(CodigoObservacion.ImpuestoIncorrecto, l.ImpuestoDeclarado, impuestoEsperado));
            return obs;
        }
    }

    /// <summary>Hechos y montos declarados de un finiquito por despido. Lean: <c>Finiquito</c>.</summary>
    public sealed class HechosFiniquito
    {
        public HechosDespido Despido { get; set; }
        public Fecha FechaSeparacion { get; set; }
        public Fecha FechaOtorgamiento { get; set; }
        /// <summary>Feriados como números de día (<see cref="Fecha.DiaAbsoluto"/>).</summary>
        public IReadOnlyList<int> Feriados { get; set; }
        public bool TieneFuero { get; set; }
        public bool ConLicencia { get; set; }
        public long CotizacionesImpagas { get; set; }
        // Montos declarados:
        public long IasDeclarada { get; set; }
        public long AvisoDeclarado { get; set; }

        public HechosFiniquito Copia() => (HechosFiniquito)MemberwiseClone();
    }

    /// <summary>
    /// Validador de finiquitos por despido. Porte de LeyesChile/Documentos/Finiquito.lean.
    /// No verifica vacaciones ni remuneraciones pendientes, que no están formalizadas.
    /// </summary>
    public static class ValidadorFiniquito
    {
        /// <summary>Lista exacta de problemas detectados; vacía si el finiquito es coherente. Lean: <c>observaciones</c>.</summary>
        public static List<Observacion> Observaciones(HechosFiniquito f)
        {
            var obs = new List<Observacion>();
            HechosDespido d = f.Despido;
            long ias = Despido.ProcedeIAS(d) ? Despido.IasQueCorresponde(d) : 0;
            long aviso = Despido.SustitutivaAviso(d);
            int otorgamiento = f.FechaOtorgamiento.DiaAbsoluto;
            int venceJudicial = Terminacion.VenceFiniquito(Calendario.Judicial, f.Feriados, f.FechaSeparacion);
            int venceAdministrativo = Terminacion.VenceFiniquito(Calendario.Administrativo, f.Feriados, f.FechaSeparacion);

            if (f.IasDeclarada < ias)
                obs.Add(new Observacion(CodigoObservacion.IasInferiorALaLegal, f.IasDeclarada, ias));
            if (f.AvisoDeclarado < aviso)
                obs.Add(new Observacion(CodigoObservacion.AvisoInferiorAlDebido, f.AvisoDeclarado, aviso));
            if (venceJudicial < otorgamiento && venceAdministrativo < otorgamiento)
                obs.Add(new Observacion(CodigoObservacion.FueraDePlazoEnAmbasLecturas));
            else if (venceAdministrativo < otorgamiento || venceJudicial < otorgamiento)
                obs.Add(new Observacion(CodigoObservacion.PlazoDependeDeLectura));
            if (f.ConLicencia && !Terminacion.InvocableConLicencia(d.Causal))
                obs.Add(new Observacion(CodigoObservacion.Causal161ConLicencia));
            if (f.TieneFuero && !Terminacion.AutorizablePorJuez(d.Causal))
                obs.Add(new Observacion(CodigoObservacion.FueroSinCausalAutorizable));
            if (!Terminacion.DespidoProduceEfecto(f.CotizacionesImpagas))
                obs.Add(new Observacion(CodigoObservacion.DespidoSinEfectoPorCotizaciones, f.CotizacionesImpagas));
            return obs;
        }
    }
}
