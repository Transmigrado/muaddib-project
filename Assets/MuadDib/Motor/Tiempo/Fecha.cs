using System;

namespace MuadDib.Motor.Tiempo
{
    /// <summary>
    /// Fecha del calendario gregoriano, en aritmética entera. Un tick de la simulación
    /// es un día: la fecha de un tick es la fecha de inicio más el número de tick.
    ///
    /// <see cref="Clave"/> coincide con <c>Fecha.clave</c> de
    /// leyes-chile-lean/LeyesChile/Nucleo/Vigencia.lean (aaaammdd).
    /// </summary>
    public readonly struct Fecha : IEquatable<Fecha>, IComparable<Fecha>
    {
        public int Anio { get; }
        public int Mes { get; }
        public int Dia { get; }

        public Fecha(int anio, int mes, int dia)
        {
            if (anio < 1 || anio > 9999) throw new ArgumentOutOfRangeException(nameof(anio));
            if (mes < 1 || mes > 12) throw new ArgumentOutOfRangeException(nameof(mes));
            if (dia < 1 || dia > DiasDelMes(anio, mes)) throw new ArgumentOutOfRangeException(nameof(dia));
            Anio = anio;
            Mes = mes;
            Dia = dia;
        }

        /// <summary>Clave numérica aaaammdd, que respeta el orden cronológico.</summary>
        public int Clave => Anio * 10000 + Mes * 100 + Dia;

        /// <summary>Días transcurridos desde el 1 de enero de 1970.</summary>
        public int DiaAbsoluto
        {
            get
            {
                // Algoritmo days_from_civil de H. Hinnant (años positivos).
                int a = Mes <= 2 ? Anio - 1 : Anio;
                int era = a / 400;
                int anioDeEra = a - era * 400;
                int diaDelAnio = (153 * (Mes > 2 ? Mes - 3 : Mes + 9) + 2) / 5 + Dia - 1;
                int diaDeEra = anioDeEra * 365 + anioDeEra / 4 - anioDeEra / 100 + diaDelAnio;
                return era * 146097 + diaDeEra - 719468;
            }
        }

        public static Fecha DesdeDiaAbsoluto(int diaAbsoluto)
        {
            // Algoritmo civil_from_days de H. Hinnant.
            int z = diaAbsoluto + 719468;
            if (z < 0) throw new ArgumentOutOfRangeException(nameof(diaAbsoluto));
            int era = z / 146097;
            int diaDeEra = z - era * 146097;
            int anioDeEra = (diaDeEra - diaDeEra / 1460 + diaDeEra / 36524 - diaDeEra / 146096) / 365;
            int diaDelAnio = diaDeEra - (365 * anioDeEra + anioDeEra / 4 - anioDeEra / 100);
            int mp = (5 * diaDelAnio + 2) / 153;
            int dia = diaDelAnio - (153 * mp + 2) / 5 + 1;
            int mes = mp < 10 ? mp + 3 : mp - 9;
            int anio = anioDeEra + era * 400 + (mes <= 2 ? 1 : 0);
            return new Fecha(anio, mes, dia);
        }

        public Fecha SumarDias(int dias) => DesdeDiaAbsoluto(DiaAbsoluto + dias);

        /// <summary>Suma meses calendario; si el día no existe en el mes de destino, usa su último día.</summary>
        public Fecha SumarMeses(int meses)
        {
            int total = Anio * 12 + (Mes - 1) + meses;
            int anio = total / 12;
            int mes = total % 12 + 1;
            return new Fecha(anio, mes, Math.Min(Dia, DiasDelMes(anio, mes)));
        }

        /// <summary>Meses completos transcurridos desde esta fecha hasta <paramref name="hasta"/> (0 si es anterior).</summary>
        public int MesesCompletosHasta(Fecha hasta)
        {
            int meses = (hasta.Anio - Anio) * 12 + (hasta.Mes - Mes);
            if (hasta.Dia < Dia) meses--;
            return meses < 0 ? 0 : meses;
        }

        public Fecha PrimerDiaDelMes => new Fecha(Anio, Mes, 1);

        public bool EsPrimerDiaDelMes => Dia == 1;

        public bool EsUltimoDiaDelMes => Dia == DiasDelMes(Anio, Mes);

        public static bool EsBisiesto(int anio) => (anio % 4 == 0 && anio % 100 != 0) || anio % 400 == 0;

        public static int DiasDelMes(int anio, int mes)
        {
            switch (mes)
            {
                case 2: return EsBisiesto(anio) ? 29 : 28;
                case 4:
                case 6:
                case 9:
                case 11: return 30;
                default: return 31;
            }
        }

        public bool Equals(Fecha otra) => Clave == otra.Clave;
        public override bool Equals(object obj) => obj is Fecha otra && Equals(otra);
        public override int GetHashCode() => Clave;
        public int CompareTo(Fecha otra) => Clave.CompareTo(otra.Clave);

        public static bool operator ==(Fecha a, Fecha b) => a.Equals(b);
        public static bool operator !=(Fecha a, Fecha b) => !a.Equals(b);
        public static bool operator <(Fecha a, Fecha b) => a.Clave < b.Clave;
        public static bool operator >(Fecha a, Fecha b) => a.Clave > b.Clave;
        public static bool operator <=(Fecha a, Fecha b) => a.Clave <= b.Clave;
        public static bool operator >=(Fecha a, Fecha b) => a.Clave >= b.Clave;

        /// <summary>Formato ISO aaaa-mm-dd, independiente de la cultura del sistema.</summary>
        public override string ToString()
        {
            return Anio.ToString("0000", System.Globalization.CultureInfo.InvariantCulture) + "-" +
                   Mes.ToString("00", System.Globalization.CultureInfo.InvariantCulture) + "-" +
                   Dia.ToString("00", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
