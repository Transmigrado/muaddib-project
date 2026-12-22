namespace MuadDib.Motor.Legal
{
    /// <summary>
    /// Código del Trabajo, arts. 67 y 68: feriado anual y feriado progresivo.
    /// Porte de LeyesChile/Trabajo/Feriado.lean.
    /// </summary>
    public static class Feriado
    {
        /// <summary>Tope de 10 años con empleadores anteriores (art. 68). Lean: <c>tope10</c>.</summary>
        public static long Tope10(long n) => n <= 10 ? n : 10;

        /// <summary>Días adicionales de feriado progresivo (art. 68). Lean: <c>diasProgresivos</c>.</summary>
        public static long DiasProgresivos(long aniosAnteriores, long aniosActuales)
        {
            Nat.Exigir(aniosAnteriores, nameof(aniosAnteriores));
            Nat.Exigir(aniosActuales, nameof(aniosActuales));
            return Nat.Resta(checked(Tope10(aniosAnteriores) + aniosActuales), 10) / 3;
        }

        /// <summary>Días base según zona (art. 67): 20 en zona extrema, 15 en el resto. Lean: <c>diasBase</c>.</summary>
        public static long DiasBase(bool zonaExtrema) => zonaExtrema ? 20 : 15;

        /// <summary>
        /// Derecho a feriado: más de <paramref name="umbralMeses"/> meses de servicio. El
        /// umbral es un parámetro porque "más de un año" admite dos lecturas (12 u 11).
        /// Lean: <c>tieneDerecho</c>.
        /// </summary>
        public static bool TieneDerecho(long umbralMeses, long mesesActuales) => umbralMeses < mesesActuales;

        /// <summary>Días hábiles de feriado anual (0 si aún no tiene derecho). Lean: <c>diasFeriado</c>.</summary>
        public static long DiasFeriado(long umbralMeses, long mesesActuales, long aniosAnteriores, bool zonaExtrema)
        {
            Nat.Exigir(umbralMeses, nameof(umbralMeses));
            Nat.Exigir(mesesActuales, nameof(mesesActuales));
            if (!TieneDerecho(umbralMeses, mesesActuales)) return 0;
            return DiasBase(zonaExtrema) + DiasProgresivos(aniosAnteriores, mesesActuales / 12);
        }
    }
}
