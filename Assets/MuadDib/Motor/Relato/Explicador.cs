using System.Collections.Generic;
using System.Globalization;
using MuadDib.Motor.Dominio;
using MuadDib.Motor.Legal;
using MuadDib.Motor.Reglas;
using MuadDib.Motor.Tiempo;

namespace MuadDib.Motor.Relato
{
    /// <summary>
    /// Pone en palabras lo que el motor calculó: la historia de una persona y el paso a
    /// paso de sus liquidaciones y finiquitos, con el artículo que se aplicó en cada paso.
    /// Solo lee el estado: no decide ni calcula nada que la simulación use después.
    /// </summary>
    public static class Explicador
    {
        private static readonly CultureInfo Formato = CultureInfo.InvariantCulture;
        private static readonly string[] Meses =
        {
            "enero", "febrero", "marzo", "abril", "mayo", "junio", "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre"
        };

        public static string Pesos(long monto)
        {
            string digitos = (monto < 0 ? -monto : monto).ToString(Formato);
            var texto = new System.Text.StringBuilder();
            for (int i = 0; i < digitos.Length; i++)
            {
                if (i > 0 && (digitos.Length - i) % 3 == 0) texto.Append('.');
                texto.Append(digitos[i]);
            }
            return (monto < 0 ? "−$" : "$") + texto;
        }

        public static string Dia(Fecha f) => f.Dia + " de " + Meses[f.Mes - 1] + " de " + f.Anio;

        public static string Mes(int anio, int mes) => Meses[mes - 1] + " de " + anio;

        /// <summary>Años cumplidos a una fecha.</summary>
        public static int Edad(Habitante h, Fecha hoy) => h.FechaNacimiento.MesesCompletosHasta(hoy) / 12;

        public static string Antiguedad(long meses)
        {
            long anios = meses / 12, resto = meses % 12;
            if (anios == 0) return resto + (resto == 1 ? " mes" : " meses");
            return anios + (anios == 1 ? " año" : " años") + (resto > 0 ? " y " + resto + (resto == 1 ? " mes" : " meses") : "");
        }

        public static string NombreCausal(Causal c)
        {
            switch (c.Tipo)
            {
                case TipoCausal.NecesidadesEmpresa: return "necesidades de la empresa (art. 161 inc. 1)";
                case TipoCausal.Desahucio: return "desahucio del empleador (art. 161 inc. 2)";
                case TipoCausal.SinCausal: return "sin causal legal";
                case TipoCausal.Art160: return "conducta imputada al trabajador (art. 160 n.º " + c.Numeral + ")";
                default:
                    switch (c.Numeral)
                    {
                        case 1: return "mutuo acuerdo (art. 159 n.º 1)";
                        case 2: return "renuncia (art. 159 n.º 2)";
                        case 4: return "vencimiento del plazo convenido (art. 159 n.º 4)";
                        case 5: return "conclusión del trabajo o servicio (art. 159 n.º 5)";
                        case 6: return "caso fortuito o fuerza mayor (art. 159 n.º 6)";
                        default: return "art. 159 n.º " + c.Numeral;
                    }
            }
        }

        public static string DescribirContrato(Sociedad s, Contrato c)
        {
            return (c.Tipo == TipoContrato.PlazoFijo ? "plazo fijo hasta el " + Dia(c.FechaTermino) : "indefinido") + ", " +
                   c.JornadaSemanal + " horas semanales, sueldo base " + Pesos(c.SueldoBase);
        }

        /// <summary>Una línea por hito de la historia de una persona.</summary>
        public static string Hito(Sociedad s, Fecha inicio, Hito h)
        {
            string fecha = inicio.SumarDias(h.Tick).ToString();
            switch (h.Tipo)
            {
                case TipoHito.ContratoCelebrado:
                {
                    Contrato c = s.Contratos[(int)h.A];
                    return fecha + "  Entra a " + s.Empresas[c.EmpresaId].Nombre + (h.B == 1 ? " (a plazo fijo)" : " (indefinido)");
                }
                case TipoHito.JornadaAdecuada:
                    return fecha + "  Su jornada baja a " + h.B + " horas, con el mismo sueldo";
                case TipoHito.SueldoAdecuado:
                    return fecha + "  Su sueldo sube a " + Pesos(h.B) + " para respetar el mínimo";
                case TipoHito.SueldoReajustado:
                    return fecha + "  Reajuste anual por inflación: su sueldo pasa a " + Pesos(h.B);
                case TipoHito.ContratoRenovado:
                    return fecha + "  Le renuevan el plazo fijo hasta el " + Dia(new Fecha((int)(h.B / 10000), (int)(h.B / 100 % 100), (int)(h.B % 100)));
                case TipoHito.ContratoTransformado:
                    return fecha + "  Su contrato pasa a indefinido (segunda renovación, art. 159 n.º 4)";
                case TipoHito.Feriado:
                    return fecha + "  Vacaciones: " + h.A + " días hábiles" + (h.B > 0 ? " (" + h.B + " progresivos)" : "");
                case TipoHito.ContratoTerminado:
                {
                    Finiquito f = s.Finiquitos[(int)h.A];
                    return fecha + "  Deja " + s.Empresas[f.EmpresaId].Nombre + ": " + NombreCausal(f.Hechos.Despido.Causal);
                }
                case TipoHito.FiniquitoOtorgado:
                    return fecha + "  Firma su finiquito" + (s.Finiquitos[(int)h.A].Total > 0 ? " por " + Pesos(s.Finiquitos[(int)h.A].Total) : "");
                case TipoHito.Hallazgo:
                {
                    Hallazgo hallazgo = s.Hallazgos[(int)h.A];
                    return fecha + "  El auditor objeta su " + (hallazgo.Documento == TipoDocumento.Liquidacion ? "liquidación" : "finiquito");
                }
                default:
                    return fecha;
            }
        }

        /// <summary>Qué significa una observación del auditor.</summary>
        public static string Observacion(Observacion o)
        {
            switch (o.Codigo)
            {
                case CodigoObservacion.SueldoBajoElMinimo:
                    return "El sueldo base está bajo el mínimo que corresponde a la jornada, " + Pesos(o.A) + " (art. 44).";
                case CodigoObservacion.HorasExtraInferiores:
                    return "Las horas extra se pagaron por " + Pesos(o.A) + "; con el recargo del 50 % correspondían " + Pesos(o.B) + " (art. 32).";
                case CodigoObservacion.GratificacionInferior:
                    return "La gratificación fue de " + Pesos(o.A) + "; el mínimo del art. 50 era " + Pesos(o.B) + ".";
                case CodigoObservacion.MutuosSobre30:
                    return "Los descuentos por mutuos con el empleador pasan del 30 % de la remuneración (art. 58).";
                case CodigoObservacion.VoluntariosSobre15:
                    return "Los descuentos voluntarios pasan del 15 % de la remuneración (art. 58).";
                case CodigoObservacion.DescuentosSobre45:
                    return "Los descuentos pasan del 45 % de la remuneración (art. 58).";
                case CodigoObservacion.Tope45DependeDeLectura:
                    return "Los descuentos pasan del 45 % solo si se cuentan los obligatorios: depende de cómo se lea el art. 58.";
                case CodigoObservacion.ImpuestoIncorrecto:
                    return "Se retuvo " + Pesos(o.A) + " de impuesto único; correspondían " + Pesos(o.B) + ".";
                case CodigoObservacion.IasInferiorALaLegal:
                    return "La indemnización por años de servicio fue de " + Pesos(o.A) + "; la legal era " + Pesos(o.B) + " (art. 163).";
                case CodigoObservacion.AvisoInferiorAlDebido:
                    return "La indemnización sustitutiva del aviso fue de " + Pesos(o.A) + "; correspondían " + Pesos(o.B) + " (art. 162).";
                case CodigoObservacion.FueraDePlazoEnAmbasLecturas:
                    return "El finiquito se otorgó fuera del plazo de diez días hábiles (art. 177), se cuenten o no los sábados.";
                case CodigoObservacion.PlazoDependeDeLectura:
                    return "El finiquito está dentro del plazo de diez días hábiles (art. 177) solo en una de las dos formas de contar los sábados.";
                case CodigoObservacion.Causal161ConLicencia:
                    return "Se invocó el art. 161 estando el trabajador con licencia médica.";
                case CodigoObservacion.FueroSinCausalAutorizable:
                    return "El trabajador tenía fuero y la causal no es de las que un juez puede autorizar (art. 174).";
                case CodigoObservacion.DespidoSinEfectoPorCotizaciones:
                    return "Había cotizaciones impagas por " + Pesos(o.A) + ": el despido no produce efecto mientras no se paguen (art. 162 inc. 5).";
                default:
                    return o.ToString();
            }
        }

        private static void Auditoria(Sociedad s, TipoDocumento tipo, int documentoId, List<string> lineas)
        {
            bool alguna = false;
            for (int i = 0; i < s.Hallazgos.Count; i++)
            {
                Hallazgo h = s.Hallazgos[i];
                if (h.Documento != tipo || h.DocumentoId != documentoId) continue;
                lineas.Add("Auditor: " + Observacion(h.Observacion));
                alguna = true;
            }
            if (!alguna) lineas.Add("Auditor: sin observaciones.");
        }

        /// <summary>El cálculo de una liquidación, paso a paso.</summary>
        public static void Liquidacion(Sociedad s, ParametrosEscenario p, Liquidacion l, List<string> lineas)
        {
            HechosLiquidacion h = l.Hechos;
            lineas.Add("Liquidación de " + Mes(l.Anio, l.Mes) + " · " + s.Empresas[l.EmpresaId].Nombre);
            lineas.Add("Sueldo base: " + Pesos(h.SueldoBase) + " por " + h.JornadaSemanal + " horas semanales.");
            lineas.Add("   El mínimo para esa jornada es " + Pesos(Nat.Div(h.IngresoMinimo * h.JornadaSemanal, h.JornadaMaxima)) +
                       ": ingreso mínimo de " + Pesos(h.IngresoMinimo) + " en proporción a " + h.JornadaSemanal + " de " + h.JornadaMaxima + " horas (art. 44).");
            if (h.MinutosExtra > 0)
            {
                long valorHora = ValidadorLiquidacion.ValorHora(h.SueldoBase, h.JornadaSemanal);
                long debido = ValidadorLiquidacion.ExtraDebido(h);
                lineas.Add("Horas extraordinarias: " + h.MinutosExtra / 60 + " h " + h.MinutosExtra % 60 + " min → " + Pesos(h.PagoExtraDeclarado) + ".");
                lineas.Add("   Valor de la hora ordinaria: " + Pesos(valorHora) + " (sueldo × 28 ÷ 30 ÷ 4 ÷ " + h.JornadaSemanal + ").");
                lineas.Add(h.PagoExtraDeclarado < debido
                    ? "   Con el recargo del 50 % (art. 32) correspondían " + Pesos(debido) + ": la empresa las pagó sin recargo."
                    : "   Cada hora se paga con un recargo del 50 % (art. 32).");
            }
            else lineas.Add("Horas extraordinarias: ninguna este mes.");
            long porcentaje = (h.SueldoBase + h.PagoExtraDeclarado) * 25 / 100;
            long tope = h.IngresoMinimo * 475 / 100 / 12;
            lineas.Add("Gratificación (art. 50): " + Pesos(h.GratificacionDeclarada) + ".");
            lineas.Add("   El menor entre el 25 % de lo ganado (" + Pesos(porcentaje) + ") y el tope de 4,75 ingresos mínimos al año, llevado al mes (" + Pesos(tope) + ").");
            lineas.Add("Total imponible: " + Pesos(l.Imponible) + ".");
            lineas.Add("Cotizaciones previsionales: −" + Pesos(h.CotizacionesObligatorias) + " (" + p.CotizacionPorMil / 10 + "," + p.CotizacionPorMil % 10 +
                       " %, tasa ilustrativa del escenario).");
            long baseTributable = Nat.Resta(l.Imponible, h.CotizacionesObligatorias);
            long decimas = Nat.Div(baseTributable * 10, h.ValorUTM);
            lineas.Add("Impuesto único de segunda categoría: −" + Pesos(h.ImpuestoDeclarado) + ".");
            lineas.Add("   Base tributable de " + Pesos(baseTributable) + " = " + decimas / 10 + "," + decimas % 10 + " UTM (UTM a " + Pesos(h.ValorUTM) + "); " +
                       (h.ImpuestoDeclarado == 0 ? "cae en el tramo exento." : "se aplica la tabla del art. 43 n.º 1 de la Ley de la Renta."));
            lineas.Add("Líquido a pagar: " + Pesos(l.Liquido) + ".");
            Auditoria(s, TipoDocumento.Liquidacion, l.Id, lineas);
        }

        /// <summary>El cálculo de un finiquito, paso a paso.</summary>
        public static void Finiquito(Sociedad s, Finiquito f, List<string> lineas)
        {
            HechosDespido d = f.Hechos.Despido;
            lineas.Add("Término del contrato con " + s.Empresas[f.EmpresaId].Nombre + " · " + Dia(f.Hechos.FechaSeparacion));
            lineas.Add("Causal: " + NombreCausal(d.Causal) + ".");
            lineas.Add("Antigüedad: " + Antiguedad(d.MesesServicio) + ", desde el " + Dia(d.FechaIngreso) + ".");

            if (!Despido.ProcedeIAS(d))
                lineas.Add("Indemnización por años de servicio: no corresponde con esta causal (se paga por el art. 161 o si un tribunal declara injustificado el despido).");
            else if (d.MesesServicio < 12)
                lineas.Add("Indemnización por años de servicio: no corresponde, el contrato duró menos de un año (art. 163).");
            else
            {
                long anios = Despido.AniosComputables(d.MesesServicio);
                long pagados = Despido.SinTopeOnceAnios(d) ? anios : Despido.TopeN(11, anios);
                bool sobreLaLey = f.Hechos.IasDeclarada > Despido.IasQueCorresponde(d);
                if (sobreLaLey) pagados = anios;
                lineas.Add("Indemnización por años de servicio (art. 163): " + Pesos(f.Hechos.IasDeclarada) + ".");
                lineas.Add("   " + pagados + (pagados == 1 ? " año" : " años") + " × " + Pesos(Despido.BaseCalculo(d)) + " de remuneración mensual.");
                if (d.MesesServicio % 12 > 6) lineas.Add("   La fracción de más de seis meses cuenta como un año.");
                if (sobreLaLey) lineas.Add("   La ley vigente pagaría solo 11 años; este escenario elimina ese tope.");
                if (pagados < anios) lineas.Add("   Tenía " + anios + " años computables, pero el máximo es de 330 días de remuneración: 11 años.");
                if (Despido.BaseCalculo(d) < d.Remuneracion)
                    lineas.Add("   Su remuneración era de " + Pesos(d.Remuneracion) + ", pero la base tiene un tope de 90 UF (art. 172).");
            }

            if (f.Hechos.AvisoDeclarado > 0)
                lineas.Add("Indemnización sustitutiva del aviso previo (art. 162): " + Pesos(f.Hechos.AvisoDeclarado) + ", un mes de remuneración por no avisar con 30 días.");
            else if (Despido.ProcedeIAS(d) && d.ConAvisoPrevio)
                lineas.Add("Sustitutiva del aviso previo: no corresponde, se avisó con 30 días de anticipación (art. 162).");

            if (d.DeclaradoInjustificado)
                lineas.Add("Recargo (art. 168): " + Pesos(f.Recargo) + ". Un tribunal declaró injustificado el despido y aumentó la indemnización en un " +
                           Despido.PorcentajeRecargo(d.Causal, d.SinMotivoPlausible) + " %.");
            lineas.Add("Total: " + Pesos(f.Total) + ".");

            Fecha a = Fecha.DesdeDiaAbsoluto(Terminacion.VenceFiniquito(Calendario.Judicial, f.Hechos.Feriados, f.Hechos.FechaSeparacion));
            Fecha b = Fecha.DesdeDiaAbsoluto(Terminacion.VenceFiniquito(Calendario.Administrativo, f.Hechos.Feriados, f.Hechos.FechaSeparacion));
            lineas.Add("Plazo para otorgarlo: diez días hábiles desde la separación (art. 177), hasta el " + Dia(a < b ? a : b) +
                       (a == b ? "." : " o el " + Dia(a < b ? b : a) + ", según se cuenten o no los sábados."));
            lineas.Add((f.Otorgado ? "Se otorgó el " : "Se otorgará el ") + Dia(f.Hechos.FechaOtorgamiento) + ".");
            if (f.Auditado) Auditoria(s, TipoDocumento.Finiquito, f.Id, lineas);
            else lineas.Add("Auditor: todavía no lo revisa.");
        }

        /// <summary>Ficha y biografía completa de una persona, como texto.</summary>
        public static void Persona(Sociedad s, Fecha inicio, Fecha hoy, Habitante h, List<string> lineas)
        {
            lineas.Add(h.Nombre + ", " + Edad(h, hoy) + " años" + (h.Profesional ? ", profesional o técnico" : ""));
            Contrato c = s.ContratoDe(h);
            lineas.Add(c == null ? "Sin contrato." : "Trabaja en " + s.Empresas[c.EmpresaId].Nombre + ": " + DescribirContrato(s, c) + ".");
            IReadOnlyList<Hito> hitos = s.HitosDe(h.Id);
            for (int i = 0; i < hitos.Count; i++) lineas.Add(Hito(s, inicio, hitos[i]));
        }
    }
}
