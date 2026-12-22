using MuadDib.Motor.Tiempo;

namespace MuadDib.Motor.Legal
{
    /// <summary>
    /// Jornada ordinaria máxima semanal según la fecha (Ley 21.561).
    /// Porte de LeyesChile/Trabajo/Jornada.lean.
    /// </summary>
    public static class Jornada
    {
        /// <summary>Máximo semanal, en horas, para una fecha dada por su clave aaaammdd. Lean: <c>jornadaSemanalClave</c>.</summary>
        public static int JornadaSemanalClave(int clave)
        {
            return 45 - (20240426 <= clave ? 1 : 0) - (20260426 <= clave ? 2 : 0) - (20280426 <= clave ? 2 : 0);
        }

        /// <summary>Lean: <c>jornadaMaximaSemanal</c>.</summary>
        public static int JornadaMaximaSemanal(Fecha fecha) => JornadaSemanalClave(fecha.Clave);
    }
}
