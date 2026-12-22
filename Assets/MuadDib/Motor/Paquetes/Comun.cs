using MuadDib.Motor.Azar;
using MuadDib.Motor.Dominio;
using MuadDib.Motor.Legal;
using MuadDib.Motor.Nucleo;
using MuadDib.Motor.Reglas;
using MuadDib.Motor.Tiempo;

namespace MuadDib.Motor.Paquetes
{
    /// <summary>Nombres de los eventos que producen los paquetes.</summary>
    public static class TiposEvento
    {
        public const string JornadaMaxima = "trabajo.jornada_maxima";
        public const string ContratoCelebrado = "contrato.celebrado";
        public const string ContratoJornadaAdecuada = "contrato.jornada_adecuada";
        public const string ContratoSueldoAdecuado = "contrato.sueldo_adecuado_al_minimo";
        public const string ContratoRenovado = "contrato.renovado";
        public const string ContratoTransformado = "contrato.transformado_en_indefinido";
        public const string ContratoTerminado = "contrato.terminado";
        public const string LiquidacionEmitida = "liquidacion.emitida";
        public const string FiniquitoEmitido = "finiquito.emitido";
        public const string FiniquitoOtorgado = "finiquito.otorgado";
        public const string FeriadoConcedido = "feriado.concedido";
        public const string IngresoMinimo = "trabajo.ingreso_minimo";
        public const string TopeIndemnizacion = "trabajo.tope_anios_indemnizacion";
        public const string ReajusteAnual = "economia.reajuste_anual";
        public const string PrecioCambiado = "empresa.precio";
        public const string PlantaCambiada = "empresa.planta_objetivo";
        public const string Hallazgo = "auditoria.hallazgo";
        public const string CierreDeMes = "mes.cierre";
    }

    /// <summary>Condiciones de un contrato nuevo (modelo de conducta de las empresas).</summary>
    internal static class Ofertas
    {
        /// <summary>
        /// Crea y registra un contrato. El sueldo se ajusta hacia arriba hasta el ingreso
        /// mínimo proporcional a la jornada (art. 44) y la duración del plazo fijo respeta
        /// el máximo del art. 159 n.º 4.
        /// </summary>
        public static Contrato Proponer(EstadoMundo estado, Empresa empresa, Habitante habitante, ref Pcg32 azar)
        {
            ParametrosEscenario p = estado.Escenario.Parametros;
            int jornadaMaxima = estado.Sociedad.JornadaMaximaVigente;

            long factorPorCien;
            if (habitante.Profesional)
                factorPorCien = azar.Ocurre(30, 1000) ? azar.Rango(400, 600) : azar.Rango(150, 320);
            else
                factorPorCien = azar.Rango(85, 140);
            long sueldoCompleto = empresa.NivelSueldo * factorPorCien / 100;

            bool completa = !azar.Ocurre((uint)p.ProbJornadaParcialPorMil, 1000);
            int jornada = completa ? jornadaMaxima : (int)azar.Rango(18, 30);
            long sueldo = sueldoCompleto * jornada / jornadaMaxima / 1000 * 1000;
            long minimo = MinimoProporcional(p.IngresoMinimo, jornada, jornadaMaxima);
            if (sueldo < minimo) sueldo = minimo;

            var contrato = new Contrato
            {
                EmpresaId = empresa.Id, HabitanteId = habitante.Id, Tipo = TipoContrato.Indefinido,
                SueldoBase = sueldo, JornadaSemanal = jornada, JornadaCompleta = completa, Vigente = true
            };
            if (azar.Ocurre((uint)p.ProbPlazoFijoPorMil, 1000))
            {
                contrato.Tipo = TipoContrato.PlazoFijo;
                contrato.MesesPlazo = (int)(habitante.Profesional ? azar.Rango(3, 24) : azar.Rango(3, 12));
            }
            return contrato;
        }

        /// <summary>Menor sueldo que cumple <see cref="Remuneraciones.SueldoRespetaMinimo"/>.</summary>
        public static long MinimoProporcional(long ingresoMinimo, long jornada, long jornadaMaxima)
        {
            return (ingresoMinimo * jornada + jornadaMaxima - 1) / jornadaMaxima;
        }

        /// <summary>Inscribe el contrato en la sociedad con su fecha de inicio (siempre un día 1).</summary>
        public static void Celebrar(EstadoMundo estado, Contrato contrato, Fecha inicio)
        {
            Sociedad s = estado.Sociedad;
            contrato.Id = s.ListaContratos.Count;
            contrato.FechaInicio = inicio;
            if (contrato.Tipo == TipoContrato.PlazoFijo)
            {
                bool profesional = s.ListaHabitantes[contrato.HabitanteId].Profesional;
                if (!PlazoFijo.DuracionValida(contrato.MesesPlazo, profesional))
                    throw new Dinero.InvarianteVioladaException("Plazo fijo de duración inválida (art. 159 n.º 4).");
                contrato.FechaTermino = inicio.SumarMeses(contrato.MesesPlazo).SumarDias(-1);
            }
            // Productividad: lo que cuesta al mes (sueldo más gratificación), más el margen inicial,
            // repartido en las horas efectivas del año. Queda fija: no sube si después sube el sueldo.
            ParametrosEscenario p = estado.Escenario.Parametros;
            long gratificacion = Nat.Min(contrato.SueldoBase * 25 / 100, p.IngresoMinimo * 475 / 100 / 12);
            contrato.JornadaAlCelebrar = contrato.JornadaSemanal;
            contrato.UnidadesPorMilHoras = checked((contrato.SueldoBase + gratificacion) * 12 * (100 + p.MargenInicialPorCien) * 10) /
                                           (contrato.JornadaSemanal * p.SemanasEfectivasAlAnio * p.PrecioReferencia);
            s.ListaContratos.Add(contrato);
            s.ListaHabitantes[contrato.HabitanteId].ContratoId = contrato.Id;
            s.Anotar(contrato.HabitanteId, inicio.DiaAbsoluto - estado.FechaInicio.DiaAbsoluto, TipoHito.ContratoCelebrado, contrato.Id,
                contrato.Tipo == TipoContrato.PlazoFijo ? 1 : 0);
            estado.Registro.Registrar(TiposEvento.ContratoCelebrado, contrato.Tipo.ToString(),
                contrato.Id, contrato.EmpresaId, contrato.HabitanteId, contrato.SueldoBase, contrato.JornadaSemanal,
                inicio.Clave);
        }
    }
}
