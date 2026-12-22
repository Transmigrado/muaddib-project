using System.Collections.Generic;
using MuadDib.Motor.Tiempo;

namespace MuadDib.Motor.Legal
{
    /// <summary>Calendarios de días hábiles del Código del Trabajo. Lean: <c>Calendario</c>.</summary>
    public enum Calendario
    {
        /// <summary>Lunes a sábado (arts. 168 y 435).</summary>
        Judicial,
        /// <summary>Lunes a viernes (art. 511 y Ley 19.880).</summary>
        Administrativo
    }

    /// <summary>
    /// Cómputo de plazos en días hábiles. Porte de LeyesChile/Nucleo/Plazos.lean.
    /// Los días son números de día desde el 1-1-1970 (<see cref="Fecha.DiaAbsoluto"/>,
    /// <c>Fecha.dia0</c> en Lean).
    /// </summary>
    public static class Plazos
    {
        /// <summary>Día de la semana: 0 = lunes, 5 = sábado, 6 = domingo. Lean: <c>diaSemana</c>.</summary>
        public static int DiaSemana(int n) => (n + 3) % 7;

        /// <summary>Lean: <c>esHabil</c>.</summary>
        public static bool EsHabil(Calendario c, IReadOnlyList<int> feriados, int n)
        {
            for (int i = 0; i < feriados.Count; i++)
                if (feriados[i] == n) return false;
            int dia = DiaSemana(n);
            if (dia == 6) return false;
            return c == Calendario.Judicial || dia != 5;
        }

        /// <summary>Primer día hábil posterior a <paramref name="d"/>, buscando a lo más <paramref name="combustible"/> días. Lean: <c>siguienteHabil</c>.</summary>
        public static int SiguienteHabil(Calendario c, IReadOnlyList<int> feriados, int d, int combustible)
        {
            while (combustible > 0)
            {
                if (EsHabil(c, feriados, d + 1)) return d + 1;
                d++;
                combustible--;
            }
            return d + 1;
        }

        /// <summary>Suma <paramref name="k"/> días hábiles a <paramref name="d"/>. Lean: <c>sumarHabiles</c>.</summary>
        public static int SumarHabiles(Calendario c, IReadOnlyList<int> feriados, int d, int k)
        {
            for (int i = 0; i < k; i++) d = SiguienteHabil(c, feriados, d, 30);
            return d;
        }
    }
}
