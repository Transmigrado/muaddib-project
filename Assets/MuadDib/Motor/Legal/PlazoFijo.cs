namespace MuadDib.Motor.Legal
{
    /// <summary>Calificación de un contrato según las reglas de transformación. Lean: <c>Calificacion</c>.</summary>
    public enum Calificacion
    {
        PlazoFijo,
        Indefinido
    }

    /// <summary>
    /// Código del Trabajo, art. 159 n.º 4: contrato a plazo fijo.
    /// Porte de LeyesChile/Trabajo/PlazoFijo.lean.
    /// </summary>
    public static class PlazoFijo
    {
        /// <summary>
        /// ¿Es válida la duración pactada? Máximo un año; dos para gerentes y personas con
        /// título profesional o técnico (la norma especial desplaza a la general).
        /// Lean: <c>Regla.resolver sistemaEspecialidad</c>.
        /// </summary>
        public static bool DuracionValida(long meses, bool profesional)
        {
            Nat.Exigir(meses, nameof(meses));
            return profesional ? meses <= 24 : meses <= 12;
        }

        /// <summary>
        /// La segunda renovación, o seguir trabajando tras el vencimiento con conocimiento
        /// del empleador, transforma el contrato en indefinido. Lean: <c>calificacion</c>.
        /// </summary>
        public static Calificacion Calificar(long renovaciones, bool continuaTrasVencimiento)
        {
            return 2 <= renovaciones || continuaTrasVencimiento ? Calificacion.Indefinido : Calificacion.PlazoFijo;
        }
    }
}
