using System.Collections.Generic;
using MuadDib.Motor.Tiempo;

namespace MuadDib.Motor.Legal
{
    /// <summary>
    /// Fuero (art. 174) y plazo del finiquito (art. 177), de LeyesChile/Trabajo/Terminacion.lean;
    /// más dos reglas que usa el validador de finiquitos:
    /// <c>invocableConLicencia</c> (LeyesChile/Cruces/LicenciaDespido.lean) y
    /// <c>despidoProduceEfecto</c> (LeyesChile/Trabajo/NulidadDespido.lean).
    /// </summary>
    public static class Terminacion
    {
        /// <summary>Causales por las que el juez puede autorizar el despido con fuero. Lean: <c>autorizablePorJuez</c>.</summary>
        public static bool AutorizablePorJuez(Causal c)
        {
            switch (c.Tipo)
            {
                case TipoCausal.Art159: return c.Numeral == 4 || c.Numeral == 5;
                case TipoCausal.Art160: return true;
                default: return false;
            }
        }

        /// <summary>Vencimiento del plazo de 10 días hábiles del art. 177. Lean: <c>venceFiniquito</c>.</summary>
        public static int VenceFiniquito(Calendario c, IReadOnlyList<int> feriados, Fecha separacion)
        {
            return Plazos.SumarHabiles(c, feriados, separacion.DiaAbsoluto, 10);
        }

        /// <summary>El art. 161 no puede invocarse durante una licencia. Lean: <c>invocableConLicencia</c>.</summary>
        public static bool InvocableConLicencia(Causal c) => !c.EsArt161;

        /// <summary>Art. 162 inc. 5: el despido solo produce efecto sin cotizaciones morosas. Lean: <c>despidoProduceEfecto</c>.</summary>
        public static bool DespidoProduceEfecto(long montoMoroso) => montoMoroso == 0;
    }
}
