using System;

namespace MuadDib.Motor.Legal
{
    /// <summary>
    /// Aritmética de los naturales de Lean (<c>Nat</c>) sobre <c>long</c>. Las reglas
    /// portadas deben usar estas operaciones para comportarse igual que su original:
    /// en Lean la resta se trunca en cero y no existen los negativos.
    ///
    /// Las reglas de este espacio de nombres son un porte de leyes-chile-lean
    /// (commit 81faf61). Cada archivo indica el .lean del que sale; ese repositorio es
    /// la fuente de verdad y estas funciones no deben apartarse de él.
    /// </summary>
    internal static class Nat
    {
        /// <summary>Resta truncada: <c>a - b</c> en Lean (0 si b ≥ a).</summary>
        public static long Resta(long a, long b) => a > b ? a - b : 0L;

        public static long Min(long a, long b) => a < b ? a : b;

        /// <summary>División de Lean: dividir por cero da cero.</summary>
        public static long Div(long a, long b) => b == 0 ? 0L : a / b;

        /// <summary>Rechaza valores que no son naturales.</summary>
        public static void Exigir(long valor, string nombre)
        {
            if (valor < 0) throw new ArgumentOutOfRangeException(nombre, "Debe ser un número natural (≥ 0).");
        }
    }
}
