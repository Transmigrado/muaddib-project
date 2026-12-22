namespace MuadDib.Motor.Legal
{
    /// <summary>
    /// Ley sobre Impuesto a la Renta, art. 43 n.º 1: impuesto único de segunda categoría.
    /// Porte de LeyesChile/Renta/SegundaCategoria.lean.
    ///
    /// Unidades, como en Lean: la renta va en décimas de UTM y el resultado es el
    /// impuesto en décimas de UTM multiplicado por 1.000.
    /// </summary>
    public static class SegundaCategoria
    {
        /// <summary>Parte de <paramref name="x"/> que cae en el tramo (a, b]. Lean: <c>enTramo</c>.</summary>
        internal static long EnTramo(long x, long a, long b) => Nat.Resta(Nat.Min(x, b), a);

        /// <summary>Impuesto × 1.000, con la renta en décimas de UTM. Lean: <c>impuesto</c>.</summary>
        public static long Impuesto(long x)
        {
            Nat.Exigir(x, nameof(x));
            return checked(
                40 * EnTramo(x, 135, 300) + 80 * EnTramo(x, 300, 500) + 135 * EnTramo(x, 500, 700) +
                230 * EnTramo(x, 700, 900) + 304 * EnTramo(x, 900, 1200) + 350 * EnTramo(x, 1200, 3100) +
                400 * Nat.Resta(x, 3100));
        }

        /// <summary>Renta líquida × 1.000. Lean: <c>liquido</c>.</summary>
        public static long Liquido(long x) => Nat.Resta(checked(1000 * x), Impuesto(x));

        /// <summary>Impuesto × 1.000 del obrero agrícola (3,5 % sobre lo que exceda de 10 UTM). Lean: <c>impuestoAgricola</c>.</summary>
        public static long ImpuestoAgricola(long x)
        {
            Nat.Exigir(x, nameof(x));
            return checked(35 * Nat.Resta(x, 100));
        }
    }
}
