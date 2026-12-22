namespace MuadDib.Motor.Legal
{
    /// <summary>
    /// Código del Trabajo, arts. 31 y 32: horas extraordinarias.
    /// Porte de LeyesChile/Trabajo/HorasExtra.lean. Los tiempos van en minutos.
    /// </summary>
    public static class HorasExtra
    {
        /// <summary>Art. 31: hasta 2 horas extraordinarias por día. Lean: <c>extraDiariaMax</c>.</summary>
        public const int ExtraDiariaMax = 2 * 60;

        /// <summary>Art. 28: jornada ordinaria diaria de hasta 10 horas. Lean: <c>ordinariaDiariaMax</c>.</summary>
        public const int OrdinariaDiariaMax = 10 * 60;

        /// <summary>
        /// Art. 32: valor de las horas extraordinarias con el recargo del 50 %.
        /// Lean: <c>pagoHorasExtra</c> (valorHora · minutos · 3 / 120, truncado).
        /// </summary>
        public static long PagoHorasExtra(long valorHora, long minutos)
        {
            Nat.Exigir(valorHora, nameof(valorHora));
            Nat.Exigir(minutos, nameof(minutos));
            return checked(valorHora * minutos * 3) / (2 * 60);
        }
    }
}
