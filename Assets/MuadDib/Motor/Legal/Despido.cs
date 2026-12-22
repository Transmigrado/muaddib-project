using System;
using MuadDib.Motor.Tiempo;

namespace MuadDib.Motor.Legal
{
    /// <summary>Clase de causal de término. Lean: constructores de <c>Causal</c>.</summary>
    public enum TipoCausal
    {
        /// <summary>Art. 161 inc. 1.</summary>
        NecesidadesEmpresa,
        /// <summary>Art. 161 inc. 2.</summary>
        Desahucio,
        /// <summary>Art. 159, con su numeral.</summary>
        Art159,
        /// <summary>Art. 160, con su numeral.</summary>
        Art160,
        /// <summary>No se invocó causal legal.</summary>
        SinCausal
    }

    /// <summary>Causal invocada para el término del contrato. Lean: <c>Causal</c>.</summary>
    public readonly struct Causal : IEquatable<Causal>
    {
        public TipoCausal Tipo { get; }
        /// <summary>Numeral del art. 159 o del art. 160; 0 en las demás causales.</summary>
        public int Numeral { get; }

        private Causal(TipoCausal tipo, int numeral)
        {
            Tipo = tipo;
            Numeral = numeral;
        }

        public static Causal NecesidadesEmpresa => new Causal(TipoCausal.NecesidadesEmpresa, 0);
        public static Causal Desahucio => new Causal(TipoCausal.Desahucio, 0);
        public static Causal SinCausal => new Causal(TipoCausal.SinCausal, 0);

        public static Causal Art159(int numeral)
        {
            if (numeral < 0) throw new ArgumentOutOfRangeException(nameof(numeral));
            return new Causal(TipoCausal.Art159, numeral);
        }

        public static Causal Art160(int numeral)
        {
            if (numeral < 0) throw new ArgumentOutOfRangeException(nameof(numeral));
            return new Causal(TipoCausal.Art160, numeral);
        }

        /// <summary>¿Es una causal del art. 161? Lean: <c>Causal.esArt161</c>.</summary>
        public bool EsArt161 => Tipo == TipoCausal.NecesidadesEmpresa || Tipo == TipoCausal.Desahucio;

        public bool Equals(Causal otra) => Tipo == otra.Tipo && Numeral == otra.Numeral;
        public override bool Equals(object obj) => obj is Causal otra && Equals(otra);
        public override int GetHashCode() => (int)Tipo * 1000 + Numeral;
    }

    /// <summary>Lecturas posibles de la base del recargo del art. 168. Lean: <c>LecturaRecargo</c>.</summary>
    public enum LecturaRecargo
    {
        /// <summary>Solo sobre la indemnización legal (art. 163 inc. 2).</summary>
        SoloLegal,
        /// <summary>Sobre la indemnización que corresponda, incluida la pactada.</summary>
        SobreLaQueCorresponda
    }

    /// <summary>Hechos relevantes de un despido. Lean: <c>Despido</c>.</summary>
    public readonly struct HechosDespido
    {
        public Causal Causal { get; }
        /// <summary>Meses de servicio continuo con el empleador.</summary>
        public long MesesServicio { get; }
        /// <summary>Última remuneración mensual devengada, en pesos.</summary>
        public long Remuneracion { get; }
        /// <summary>Valor de la UF, en pesos.</summary>
        public long ValorUF { get; }
        public Fecha FechaIngreso { get; }
        /// <summary>Indemnización por años de servicio pactada (0 si no hay pacto).</summary>
        public long IasPactada { get; }
        /// <summary>Se dio aviso con 30 días de anticipación.</summary>
        public bool ConAvisoPrevio { get; }
        /// <summary>El tribunal declaró el despido injustificado, indebido o improcedente.</summary>
        public bool DeclaradoInjustificado { get; }
        /// <summary>El tribunal declaró además el despido carente de motivo plausible.</summary>
        public bool SinMotivoPlausible { get; }

        public HechosDespido(Causal causal, long mesesServicio, long remuneracion, long valorUF, Fecha fechaIngreso,
            long iasPactada, bool conAvisoPrevio, bool declaradoInjustificado, bool sinMotivoPlausible)
        {
            Nat.Exigir(mesesServicio, nameof(mesesServicio));
            Nat.Exigir(remuneracion, nameof(remuneracion));
            Nat.Exigir(valorUF, nameof(valorUF));
            Nat.Exigir(iasPactada, nameof(iasPactada));
            Causal = causal;
            MesesServicio = mesesServicio;
            Remuneracion = remuneracion;
            ValorUF = valorUF;
            FechaIngreso = fechaIngreso;
            IasPactada = iasPactada;
            ConAvisoPrevio = conAvisoPrevio;
            DeclaradoInjustificado = declaradoInjustificado;
            SinMotivoPlausible = sinMotivoPlausible;
        }
    }

    /// <summary>
    /// Código del Trabajo, arts. 161, 162, 163, 168, 172 y 7° transitorio: término del
    /// contrato e indemnizaciones. Porte de LeyesChile/Trabajo/Despido.lean.
    /// Montos en pesos; 30 días de remuneración = 1 remuneración mensual.
    /// </summary>
    public static class Despido
    {
        /// <summary>Fecha de corte del art. 7° transitorio (14-08-1981). Lean: <c>fechaCorte7Transitorio</c>.</summary>
        public static readonly Fecha FechaCorte7Transitorio = new Fecha(1981, 8, 14);

        /// <summary><paramref name="n"/> limitado superiormente por <paramref name="t"/>. Lean: <c>topeN</c>.</summary>
        public static long TopeN(long t, long n) => n <= t ? n : t;

        /// <summary>Ingresó antes del 14-08-1981: sin máximo de 330 días. Lean: <c>sinTopeOnceAnios</c>.</summary>
        public static bool SinTopeOnceAnios(in HechosDespido d) => !(FechaCorte7Transitorio <= d.FechaIngreso);

        /// <summary>Remuneración base con tope de 90 UF (art. 172). Lean: <c>baseCalculo</c>.</summary>
        public static long BaseCalculo(in HechosDespido d) => TopeN(checked(90 * d.ValorUF), d.Remuneracion);

        /// <summary>
        /// Años completos más uno por una fracción superior a seis meses (art. 163 inc. 2).
        /// Lean: <c>aniosComputables</c>.
        /// </summary>
        public static long AniosComputables(long meses)
        {
            Nat.Exigir(meses, nameof(meses));
            return meses / 12 + (6 < meses % 12 ? 1 : 0);
        }

        /// <summary>Indemnización legal por años de servicio. Lean: <c>iasLegal</c>.</summary>
        public static long IasLegal(in HechosDespido d)
        {
            if (d.MesesServicio < 12) return 0;
            long anios = AniosComputables(d.MesesServicio);
            return checked(BaseCalculo(d) * (SinTopeOnceAnios(d) ? anios : TopeN(11, anios)));
        }

        /// <summary>
        /// Variante para escenarios de reforma: la indemnización legal con otro máximo de
        /// años (0 = sin máximo). NO está en leyes-chile-lean; con un tope de 11 coincide
        /// con <see cref="IasLegal"/>, que es la regla vigente.
        /// </summary>
        public static long IasConTopeDeAnios(in HechosDespido d, long topeAnios)
        {
            Nat.Exigir(topeAnios, nameof(topeAnios));
            if (d.MesesServicio < 12) return 0;
            long anios = AniosComputables(d.MesesServicio);
            return checked(BaseCalculo(d) * (SinTopeOnceAnios(d) || topeAnios == 0 ? anios : TopeN(topeAnios, anios)));
        }

        /// <summary>La pactada si es superior a la legal (art. 163 inc. 1). Lean: <c>iasQueCorresponde</c>.</summary>
        public static long IasQueCorresponde(in HechosDespido d)
        {
            if (d.MesesServicio < 12) return 0;
            long legal = IasLegal(d);
            return legal < d.IasPactada ? d.IasPactada : legal;
        }

        /// <summary>Porcentaje de recargo del art. 168. Lean: <c>porcentajeRecargo</c>.</summary>
        public static long PorcentajeRecargo(Causal c, bool sinMotivoPlausible)
        {
            switch (c.Tipo)
            {
                case TipoCausal.NecesidadesEmpresa:
                case TipoCausal.Desahucio:
                    return 30;
                case TipoCausal.Art159:
                case TipoCausal.SinCausal:
                    return 50;
                case TipoCausal.Art160:
                    return sinMotivoPlausible && (c.Numeral == 1 || c.Numeral == 5 || c.Numeral == 6) ? 100 : 80;
                default:
                    throw new ArgumentOutOfRangeException(nameof(c));
            }
        }

        /// <summary>Base del recargo según la lectura elegida. Lean: <c>baseRecargo</c>.</summary>
        public static long BaseRecargo(LecturaRecargo l, in HechosDespido d)
        {
            return l == LecturaRecargo.SoloLegal ? IasLegal(d) : IasQueCorresponde(d);
        }

        /// <summary>Recargo del art. 168 (solo si el despido fue declarado injustificado). Lean: <c>recargo</c>.</summary>
        public static long Recargo(LecturaRecargo l, in HechosDespido d)
        {
            if (!d.DeclaradoInjustificado) return 0;
            return checked(BaseRecargo(l, d) * PorcentajeRecargo(d.Causal, d.SinMotivoPlausible)) / 100;
        }

        /// <summary>¿Procede la indemnización por años de servicio? Lean: <c>procedeIAS</c>.</summary>
        public static bool ProcedeIAS(in HechosDespido d) => d.Causal.EsArt161 || d.DeclaradoInjustificado;

        /// <summary>Indemnización sustitutiva del aviso previo (arts. 162 inc. 4 y 168). Lean: <c>sustitutivaAviso</c>.</summary>
        public static long SustitutivaAviso(in HechosDespido d)
        {
            return !d.ConAvisoPrevio && ProcedeIAS(d) ? BaseCalculo(d) : 0;
        }

        /// <summary>Total a pagar por el término del contrato. Lean: <c>totalIndemnizaciones</c>.</summary>
        public static long TotalIndemnizaciones(LecturaRecargo l, in HechosDespido d)
        {
            return checked(SustitutivaAviso(d) + (ProcedeIAS(d) ? IasQueCorresponde(d) : 0) + Recargo(l, d));
        }
    }
}
