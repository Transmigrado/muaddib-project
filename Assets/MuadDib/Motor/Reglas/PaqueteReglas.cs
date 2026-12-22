using MuadDib.Motor.Nucleo;
using MuadDib.Motor.Tiempo;

namespace MuadDib.Motor.Reglas
{
    /// <summary>Las capas de reglas, separadas explícitamente.</summary>
    public enum Capa
    {
        /// <summary>Mecánica del motor (pagos, estadísticas): no modela nada.</summary>
        Nucleo,
        /// <summary>Exacta: portada desde leyes-chile-lean y verificada contra Lean.</summary>
        Legal,
        /// <summary>Modelo calibrable: no es una verdad y debe poder cambiarse.</summary>
        Economica,
        /// <summary>Modelo estocástico de conducta, alimentado por el PRNG con semilla.</summary>
        Conducta
    }

    /// <summary>
    /// Período de vigencia de una norma. Porte de LeyesChile/Nucleo/Vigencia.lean.
    /// </summary>
    public readonly struct Vigencia
    {
        public Fecha Desde { get; }
        /// <summary>Último día de vigencia; null = vigente sin término.</summary>
        public Fecha? Hasta { get; }

        public Vigencia(Fecha desde, Fecha? hasta = null)
        {
            Desde = desde;
            Hasta = hasta;
        }

        public static Vigencia Siempre => new Vigencia(new Fecha(1, 1, 1));

        /// <summary>¿Rige la norma en la fecha dada? Lean: <c>Vigencia.rige</c>.</summary>
        public bool Rige(Fecha f) => Desde <= f && (!Hasta.HasValue || f <= Hasta.Value);
    }

    /// <summary>
    /// Un paquete de reglas versionado. Declara su capa, su jurisdicción, su vigencia,
    /// qué hechos lee y qué efectos produce. Un escenario es una lista ordenada de
    /// paquetes más sus parámetros; la simulación solo ejecuta los que rigen en la fecha.
    /// </summary>
    public abstract class PaqueteReglas : ISistema
    {
        public abstract string Id { get; }
        public virtual string Version => "1";
        public abstract Capa Capa { get; }
        public virtual string Jurisdiccion => "CL";
        public virtual Vigencia Vigencia => Vigencia.Siempre;
        /// <summary>De dónde sale la regla: archivos de leyes-chile-lean, o "modelo" si no es legal.</summary>
        public abstract string Fuente { get; }
        /// <summary>Hechos del mundo que el paquete lee.</summary>
        public abstract string[] Lee { get; }
        /// <summary>Efectos que el paquete produce.</summary>
        public abstract string[] Produce { get; }

        public string Nombre => Id + "@" + Version;

        public abstract void Ejecutar(EstadoMundo estado);
    }
}
