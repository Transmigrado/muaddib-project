namespace MuadDib.Motor.Legal
{
    /// <summary>Descuentos de una liquidación, en pesos (art. 58). Lean: <c>Descuentos</c>.</summary>
    public readonly struct Descuentos
    {
        /// <summary>Inc. 1: impuestos, cotizaciones, cuotas sindicales, créditos sociales.</summary>
        public long Obligatorios { get; }
        /// <summary>Inc. 2: mutuos otorgados por el empleador (tope 30 %).</summary>
        public long MutuosEmpleador { get; }
        /// <summary>Inc. 2: otras cuotas de vivienda, ahorro y educación.</summary>
        public long ViviendaEducacion { get; }
        /// <summary>Inc. 3: pagos de cualquier naturaleza (tope 15 %).</summary>
        public long Voluntarios { get; }

        public Descuentos(long obligatorios, long mutuosEmpleador, long viviendaEducacion, long voluntarios)
        {
            Nat.Exigir(obligatorios, nameof(obligatorios));
            Nat.Exigir(mutuosEmpleador, nameof(mutuosEmpleador));
            Nat.Exigir(viviendaEducacion, nameof(viviendaEducacion));
            Nat.Exigir(voluntarios, nameof(voluntarios));
            Obligatorios = obligatorios;
            MutuosEmpleador = mutuosEmpleador;
            ViviendaEducacion = viviendaEducacion;
            Voluntarios = voluntarios;
        }
    }

    /// <summary>Lecturas del tope del 45 % del art. 58 inc. 4. Lean: <c>LecturaTope45</c>.</summary>
    public enum LecturaTope45
    {
        /// <summary>"Cualquiera sea el fundamento": todos los descuentos, obligatorios incluidos.</summary>
        Literal,
        /// <summary>Dirección del Trabajo: solo los facultativos de los incs. 2 y 3.</summary>
        DireccionDelTrabajo
    }

    /// <summary>
    /// Código del Trabajo, arts. 44 y 50: sueldo mínimo y gratificación.
    /// Porte de LeyesChile/Trabajo/Remuneraciones.lean.
    /// </summary>
    public static class Remuneraciones
    {
        /// <summary>
        /// Art. 44 inc. 3: el sueldo respeta el ingreso mínimo, proporcional a la jornada
        /// pactada. Lean: <c>sueldoRespetaMinimo</c>. Se compara sin dividir.
        /// </summary>
        public static bool SueldoRespetaMinimo(long sueldo, long ingresoMinimo, long jornadaPactada, long jornadaOrdinaria)
        {
            Nat.Exigir(sueldo, nameof(sueldo));
            Nat.Exigir(ingresoMinimo, nameof(ingresoMinimo));
            Nat.Exigir(jornadaPactada, nameof(jornadaPactada));
            Nat.Exigir(jornadaOrdinaria, nameof(jornadaOrdinaria));
            return checked(ingresoMinimo * jornadaPactada <= sueldo * jornadaOrdinaria);
        }

        /// <summary>
        /// Art. 50: 25 % de lo devengado en el año, con tope de 4,75 ingresos mínimos.
        /// En pesos. Lean: <c>gratificacionArt50</c>.
        /// </summary>
        public static long GratificacionArt50(long remAnual, long ingresoMinimo)
        {
            Nat.Exigir(remAnual, nameof(remAnual));
            Nat.Exigir(ingresoMinimo, nameof(ingresoMinimo));
            long veinticinco = checked(remAnual * 25) / 100;
            long tope = checked(ingresoMinimo * 475) / 100;
            return veinticinco <= tope ? veinticinco : tope;
        }

        /// <summary>Suma sujeta al tope del 45 % según la lectura. Lean: <c>sujetoAlTope</c>.</summary>
        public static long SujetoAlTope(LecturaTope45 l, Descuentos d)
        {
            long facultativos = checked(d.MutuosEmpleador + d.ViviendaEducacion + d.Voluntarios);
            return l == LecturaTope45.Literal ? checked(d.Obligatorios + facultativos) : facultativos;
        }

        /// <summary>¿Cumple la liquidación con los topes del art. 58? Lean: <c>cumpleArt58</c>.</summary>
        public static bool CumpleArt58(LecturaTope45 l, long rem, Descuentos d)
        {
            Nat.Exigir(rem, nameof(rem));
            return checked(100 * d.MutuosEmpleador <= 30 * rem) &&
                   checked(100 * d.Voluntarios <= 15 * rem) &&
                   checked(100 * SujetoAlTope(l, d) <= 45 * rem);
        }
    }
}
