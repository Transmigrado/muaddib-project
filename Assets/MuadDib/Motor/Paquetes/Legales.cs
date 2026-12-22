using System.Collections.Generic;
using MuadDib.Motor.Dominio;
using MuadDib.Motor.Legal;
using MuadDib.Motor.Nucleo;
using MuadDib.Motor.Reglas;
using MuadDib.Motor.Tiempo;

namespace MuadDib.Motor.Paquetes
{
    /// <summary>Fija la jornada ordinaria máxima semanal según el calendario de la Ley 21.561.</summary>
    public sealed class PaqueteJornadaLey21561 : PaqueteReglas
    {
        public override string Id => "cl.trabajo.jornada-maxima";
        public override string Version => "ley-21561";
        public override Capa Capa => Capa.Legal;
        public override string Fuente => "LeyesChile/Trabajo/Jornada.lean";
        public override string[] Lee => new[] { "fecha" };
        public override string[] Produce => new[] { "jornadaMaximaVigente" };

        public override void Ejecutar(EstadoMundo estado)
        {
            Fijar(estado, Legal.Jornada.JornadaMaximaSemanal(estado.Fecha));
        }

        internal static void Fijar(EstadoMundo estado, int horas)
        {
            if (estado.Sociedad.JornadaMaximaVigente == horas) return;
            estado.Sociedad.JornadaMaximaVigente = horas;
            estado.Registro.Registrar(TiposEvento.JornadaMaxima, "", horas);
        }
    }

    /// <summary>
    /// Reforma hipotética: jornada ordinaria máxima de 36 horas desde una fecha dada.
    /// No existe en la ley ni en leyes-chile-lean; sirve para comparar escenarios. Debe
    /// ir después de <see cref="PaqueteJornadaLey21561"/>, al que desplaza mientras rige.
    /// </summary>
    public sealed class PaqueteJornada36Horas : PaqueteReglas
    {
        private readonly Vigencia _vigencia;

        public PaqueteJornada36Horas(Fecha desde)
        {
            _vigencia = new Vigencia(desde);
        }

        public override string Id => "cl.trabajo.jornada-maxima";
        public override string Version => "hipotesis-36-horas";
        public override Capa Capa => Capa.Legal;
        public override Vigencia Vigencia => _vigencia;
        public override string Fuente => "hipótesis de escenario (sin respaldo en Lean)";
        public override string[] Lee => new[] { "fecha" };
        public override string[] Produce => new[] { "jornadaMaximaVigente" };

        public override void Ejecutar(EstadoMundo estado)
        {
            PaqueteJornadaLey21561.Fijar(estado, 36);
        }
    }

    /// <summary>
    /// Reforma hipotética: ingreso mínimo mensual de un monto dado desde una fecha. Los
    /// sueldos que queden bajo el mínimo se adecuan en la liquidación siguiente (art. 44).
    /// </summary>
    public sealed class PaqueteIngresoMinimoHipotetico : PaqueteReglas
    {
        private readonly Fecha _desde;
        private readonly long _monto;

        public PaqueteIngresoMinimoHipotetico(Fecha desde, long monto)
        {
            _desde = desde;
            _monto = monto;
        }

        public override string Id => "cl.trabajo.ingreso-minimo";
        public override string Version => "hipotesis-" + _monto;
        public override Capa Capa => Capa.Legal;
        public override Vigencia Vigencia => new Vigencia(_desde);
        public override string Fuente => "hipótesis de escenario (sin respaldo en Lean)";
        public override string[] Lee => new[] { "fecha" };
        public override string[] Produce => new[] { "ingresoMinimo" };

        public override void Ejecutar(EstadoMundo estado)
        {
            ParametrosEscenario p = estado.Escenario.Parametros;
            if (estado.Fecha != _desde || p.IngresoMinimo >= _monto) return;
            p.IngresoMinimo = _monto;
            estado.Registro.Registrar(TiposEvento.IngresoMinimo, "reforma", _monto);
        }
    }

    /// <summary>
    /// Reforma hipotética: la indemnización por años de servicio deja de tener el máximo
    /// de 330 días de remuneración (11 años) desde una fecha. El tope de 90 UF se mantiene.
    /// </summary>
    public sealed class PaqueteIndemnizacionSinTopeDeAnios : PaqueteReglas
    {
        private readonly Fecha _desde;

        public PaqueteIndemnizacionSinTopeDeAnios(Fecha desde)
        {
            _desde = desde;
        }

        public override string Id => "cl.trabajo.indemnizacion-tope-anios";
        public override string Version => "hipotesis-sin-tope";
        public override Capa Capa => Capa.Legal;
        public override Vigencia Vigencia => new Vigencia(_desde);
        public override string Fuente => "hipótesis de escenario (sin respaldo en Lean); la regla vigente es LeyesChile/Trabajo/Despido.lean";
        public override string[] Lee => new[] { "fecha" };
        public override string[] Produce => new[] { "topeAniosIndemnizacion" };

        public override void Ejecutar(EstadoMundo estado)
        {
            ParametrosEscenario p = estado.Escenario.Parametros;
            if (estado.Fecha != _desde) return;
            p.TopeAniosIndemnizacion = 0;
            estado.Registro.Registrar(TiposEvento.TopeIndemnizacion, "reforma", 0);
        }
    }

    /// <summary>
    /// La UF y la UTM siguen al índice de precios, como ocurre con las unidades reajustables
    /// reales. Sin esto, la inflación achicaría el tope de 90 UF y los tramos del impuesto.
    /// No está formalizado en Lean: es un supuesto del modelo.
    /// </summary>
    public sealed class PaqueteUnidadesReajustables : PaqueteReglas
    {
        private long _ufInicial, _utmInicial;

        public override string Id => "cl.unidades-reajustables";
        public override Capa Capa => Capa.Legal;
        public override string Fuente => "supuesto del modelo: UF y UTM reajustadas por el índice de precios (sin respaldo en Lean)";
        public override string[] Lee => new[] { "meses.indicePrecios" };
        public override string[] Produce => new[] { "valorUF", "valorUTM" };

        public override void Ejecutar(EstadoMundo estado)
        {
            ParametrosEscenario p = estado.Escenario.Parametros;
            if (estado.Tick == 0)
            {
                _ufInicial = p.ValorUF;
                _utmInicial = p.ValorUTM;
            }
            IReadOnlyList<EstadisticasMes> meses = estado.Sociedad.Meses;
            if (!estado.Fecha.EsPrimerDiaDelMes || meses.Count == 0 || _ufInicial == 0) return;
            long indice = meses[meses.Count - 1].IndicePrecios;
            p.ValorUF = _ufInicial * indice / 1000;
            p.ValorUTM = _utmInicial * indice / 1000;
        }
    }

    /// <summary>
    /// Liquidación mensual, el último día de cada mes: adecua los contratos a la
    /// jornada máxima y al ingreso mínimo vigentes, calcula horas extra con recargo,
    /// gratificación del art. 50 e impuesto único, y deja los pagos como obligaciones.
    /// </summary>
    public sealed class PaqueteLiquidacionMensual : PaqueteReglas
    {
        public override string Id => "cl.trabajo.liquidacion-mensual";
        public override Capa Capa => Capa.Legal;
        public override string Fuente =>
            "LeyesChile/Documentos/Liquidacion.lean, Trabajo/Remuneraciones.lean, Trabajo/HorasExtra.lean, Renta/SegundaCategoria.lean";
        public override string[] Lee => new[] { "contratos", "minutosExtraMes", "jornadaMaximaVigente", "ingresoMinimo", "valorUTM", "cotizacionPorMil" };
        public override string[] Produce => new[] { "liquidaciones", "obligaciones", "contratos.jornada", "contratos.sueldo" };

        public override void Ejecutar(EstadoMundo estado)
        {
            Fecha hoy = estado.Fecha;
            if (!hoy.EsUltimoDiaDelMes) return;
            Sociedad s = estado.Sociedad;
            ParametrosEscenario p = estado.Escenario.Parametros;
            int jornadaMaxima = s.JornadaMaximaVigente;

            for (int i = 0; i < s.ListaHabitantes.Count; i++)
            {
                Habitante h = s.ListaHabitantes[i];
                Contrato c = s.ContratoDe(h);
                if (c == null) continue;
                Adecuar(estado, c, jornadaMaxima, p.IngresoMinimo);

                var hechos = new HechosLiquidacion
                {
                    SueldoBase = c.SueldoBase, IngresoMinimo = p.IngresoMinimo, JornadaSemanal = c.JornadaSemanal,
                    JornadaMaxima = jornadaMaxima, MinutosExtra = c.MinutosExtraMes, ValorUTM = p.ValorUTM,
                    GratificacionArt50 = true
                };
                hechos.PagoExtraDeclarado = c.ExtraSinRecargoMes
                    ? ValidadorLiquidacion.ValorHora(c.SueldoBase, c.JornadaSemanal) * c.MinutosExtraMes / 60
                    : ValidadorLiquidacion.ExtraDebido(hechos);
                hechos.GratificacionDeclarada = ValidadorLiquidacion.GratificacionDebida(hechos);
                long imponible = ValidadorLiquidacion.Imponible(hechos);
                long cotizaciones = imponible * p.CotizacionPorMil / 1000;
                hechos.CotizacionesObligatorias = cotizaciones;
                long impuesto = ValidadorLiquidacion.ImpuestoEsperado(hechos);
                hechos.ImpuestoDeclarado = impuesto;
                hechos.Descuentos = new Descuentos(cotizaciones + impuesto, 0, 0, 0);
                long liquido = imponible - cotizaciones - impuesto;

                var liquidacion = new Liquidacion
                {
                    Id = s.ListaLiquidaciones.Count, ContratoId = c.Id, EmpresaId = c.EmpresaId, HabitanteId = h.Id,
                    Anio = hoy.Anio, Mes = hoy.Mes, Hechos = hechos, Imponible = imponible, Liquido = liquido
                };
                s.ListaLiquidaciones.Add(liquidacion);
                estado.Registro.Registrar(TiposEvento.LiquidacionEmitida, "",
                    liquidacion.Id, c.Id, imponible, cotizaciones, impuesto, liquido);

                Empresa e = s.ListaEmpresas[c.EmpresaId];
                e.CostoLaboralMes += imponible;
                h.IngresoLiquido += liquido;
                if (liquido > 0) s.Deber(TipoObligacion.Sueldo, e.Cuenta, h.Cuenta, liquido, c.Id, e.Id, estado.Tick);
                if (cotizaciones > 0) s.Deber(TipoObligacion.Cotizacion, e.Cuenta, s.CuentaPrevision, cotizaciones, c.Id, e.Id, estado.Tick);
                if (impuesto > 0) s.Deber(TipoObligacion.Impuesto, e.Cuenta, s.CuentaFisco, impuesto, c.Id, e.Id, estado.Tick);

                c.MinutosExtraMes = 0;
                c.ExtraSinRecargoMes = false;
            }
        }

        /// <summary>
        /// Una rebaja de la jornada máxima reduce la jornada pactada sin rebajar el sueldo
        /// (Ley 21.561), y puede dejar un sueldo parcial bajo el mínimo proporcional (art. 44).
        /// </summary>
        private static void Adecuar(EstadoMundo estado, Contrato c, int jornadaMaxima, long ingresoMinimo)
        {
            if (c.JornadaSemanal > jornadaMaxima)
            {
                c.JornadaSemanal = jornadaMaxima;
                estado.Registro.Registrar(TiposEvento.ContratoJornadaAdecuada, "", c.Id, jornadaMaxima);
                estado.Sociedad.Anotar(c.HabitanteId, estado.Tick, TipoHito.JornadaAdecuada, c.Id, jornadaMaxima);
            }
            if (!Remuneraciones.SueldoRespetaMinimo(c.SueldoBase, ingresoMinimo, c.JornadaSemanal, jornadaMaxima))
            {
                c.SueldoBase = Ofertas.MinimoProporcional(ingresoMinimo, c.JornadaSemanal, jornadaMaxima);
                estado.Registro.Registrar(TiposEvento.ContratoSueldoAdecuado, "", c.Id, c.SueldoBase);
                estado.Sociedad.Anotar(c.HabitanteId, estado.Tick, TipoHito.SueldoAdecuado, c.Id, c.SueldoBase);
            }
        }
    }

    /// <summary>
    /// Pone término a los contratos decididos y emite sus finiquitos: indemnización por
    /// años de servicio (tope de 90 UF y 11 años), sustitutiva del aviso y recargo.
    /// </summary>
    public sealed class PaqueteFiniquito : PaqueteReglas
    {
        public override string Id => "cl.trabajo.finiquito";
        public override Capa Capa => Capa.Legal;
        public override string Fuente => "LeyesChile/Trabajo/Despido.lean, Trabajo/Terminacion.lean, Documentos/Finiquito.lean";
        public override string[] Lee => new[] { "terminosDecididos", "contratos", "obligaciones.cotizaciones", "valorUF", "feriados", "lecturaRecargo" };
        public override string[] Produce => new[] { "finiquitos", "contratos.vigente", "habitantes.contrato" };

        public override void Ejecutar(EstadoMundo estado)
        {
            Sociedad s = estado.Sociedad;
            if (s.TerminosDecididos.Count == 0) return;
            ParametrosEscenario p = estado.Escenario.Parametros;
            IReadOnlyList<int> feriados = estado.Escenario.Feriados;
            Fecha hoy = estado.Fecha;

            for (int i = 0; i < s.TerminosDecididos.Count; i++)
            {
                DecisionTermino t = s.TerminosDecididos[i];
                Contrato c = s.ListaContratos[t.ContratoId];
                if (!c.Vigente) continue;

                var despido = new HechosDespido(
                    t.Causal, c.FechaInicio.MesesCompletosHasta(hoy.SumarDias(1)), c.SueldoBase, p.ValorUF,
                    c.FechaInicio, 0, t.ConAvisoPrevio, t.DeclaradoInjustificado, t.SinMotivoPlausible);
                // Nunca menos que la ley vigente; más, si el escenario sube o elimina el tope de años.
                long ias = Despido.ProcedeIAS(despido)
                    ? System.Math.Max(Despido.IasQueCorresponde(despido), Despido.IasConTopeDeAnios(despido, p.TopeAniosIndemnizacion)) : 0;
                long aviso = Despido.SustitutivaAviso(despido);
                long recargo = Despido.Recargo(p.LecturaRecargo, despido);

                long cotizacionesImpagas = 0;
                for (int k = 0; k < s.ObligacionesPendientes.Count; k++)
                {
                    Obligacion o = s.ListaObligaciones[s.ObligacionesPendientes[k]];
                    if (o.ContratoId == c.Id && o.Tipo == TipoObligacion.Cotizacion) cotizacionesImpagas += o.Monto;
                }

                int diaOtorgamiento = Plazos.SumarHabiles(Calendario.Administrativo, feriados, hoy.DiaAbsoluto, t.DiasHabilesHastaOtorgar);
                var finiquito = new Finiquito
                {
                    Id = s.ListaFiniquitos.Count, ContratoId = c.Id, EmpresaId = c.EmpresaId, HabitanteId = c.HabitanteId,
                    Hechos = new HechosFiniquito
                    {
                        Despido = despido, FechaSeparacion = hoy, FechaOtorgamiento = Fecha.DesdeDiaAbsoluto(diaOtorgamiento),
                        Feriados = feriados, TieneFuero = false, ConLicencia = false,
                        CotizacionesImpagas = cotizacionesImpagas, IasDeclarada = ias, AvisoDeclarado = aviso
                    },
                    Recargo = recargo, Total = ias + aviso + recargo,
                    TickOtorgamiento = estado.Tick + (diaOtorgamiento - hoy.DiaAbsoluto)
                };
                s.ListaFiniquitos.Add(finiquito);
                s.FiniquitosPorOtorgar.Add(finiquito.Id);

                c.Vigente = false;
                c.FechaFin = hoy;
                c.CausalFin = t.Causal;
                s.ListaHabitantes[c.HabitanteId].ContratoId = -1;
                s.Anotar(c.HabitanteId, estado.Tick, TipoHito.ContratoTerminado, finiquito.Id);

                estado.Registro.Registrar(TiposEvento.ContratoTerminado, t.Causal.Tipo.ToString(), c.Id, t.Causal.Numeral, despido.MesesServicio);
                estado.Registro.Registrar(TiposEvento.FiniquitoEmitido, "", finiquito.Id, c.Id, ias, aviso, recargo, finiquito.Hechos.FechaOtorgamiento.Clave);
            }
            s.TerminosDecididos.Clear();
        }
    }

    /// <summary>
    /// Auditor: al cierre de cada mes valida las liquidaciones del mes y los finiquitos
    /// otorgados contra las reglas legales, y registra cada inconsistencia.
    /// </summary>
    public sealed class PaqueteAuditoriaMensual : PaqueteReglas
    {
        public override string Id => "cl.auditoria.mensual";
        public override Capa Capa => Capa.Legal;
        public override string Fuente => "LeyesChile/Documentos/Liquidacion.lean, Documentos/Finiquito.lean";
        public override string[] Lee => new[] { "liquidaciones", "finiquitos" };
        public override string[] Produce => new[] { "hallazgos" };

        public override void Ejecutar(EstadoMundo estado)
        {
            if (!estado.Fecha.EsUltimoDiaDelMes) return;
            Sociedad s = estado.Sociedad;

            for (int i = s.LiquidacionesAuditadas; i < s.ListaLiquidaciones.Count; i++)
            {
                Liquidacion l = s.ListaLiquidaciones[i];
                Anotar(estado, TipoDocumento.Liquidacion, l.Id, l.HabitanteId, ValidadorLiquidacion.Observaciones(l.Hechos));
            }
            s.LiquidacionesAuditadas = s.ListaLiquidaciones.Count;

            for (int i = 0; i < s.ListaFiniquitos.Count; i++)
            {
                Finiquito f = s.ListaFiniquitos[i];
                if (!f.Otorgado || f.Auditado) continue;
                f.Auditado = true;
                Anotar(estado, TipoDocumento.Finiquito, f.Id, f.HabitanteId, ValidadorFiniquito.Observaciones(f.Hechos));
            }
        }

        private static void Anotar(EstadoMundo estado, TipoDocumento tipo, int documentoId, int habitanteId, List<Observacion> observaciones)
        {
            for (int i = 0; i < observaciones.Count; i++)
            {
                Observacion o = observaciones[i];
                estado.Sociedad.ListaHallazgos.Add(new Hallazgo
                {
                    Tick = estado.Tick, Documento = tipo, DocumentoId = documentoId, Observacion = o
                });
                estado.Sociedad.Anotar(habitanteId, estado.Tick, TipoHito.Hallazgo, estado.Sociedad.ListaHallazgos.Count - 1);
                estado.Registro.Registrar(TiposEvento.Hallazgo, o.Codigo.ToString(), (long)tipo, documentoId, o.A, o.B);
            }
        }
    }
}

namespace MuadDib.Motor.Paquetes
{
    /// <summary>
    /// Feriado anual: quien lleva más de un año de servicio tiene 15 días hábiles de
    /// vacaciones con remuneración íntegra (art. 67), más un día por cada tres años sobre
    /// los diez (art. 68). El cuándo se toman es conducta: cada persona tiene un mes
    /// preferido por año. No cambia ningún pago.
    ///
    /// No modela el feriado proporcional al terminar el contrato, que no está formalizado.
    /// </summary>
    public sealed class PaqueteFeriadoAnual : PaqueteReglas
    {
        private static readonly ulong DominioFeriado = Azar.DominioAzar.De("conducta.feriado");

        public override string Id => "cl.trabajo.feriado-anual";
        public override Capa Capa => Capa.Legal;
        public override string Fuente => "LeyesChile/Trabajo/Feriado.lean; la fecha en que se toma es un modelo";
        public override string[] Lee => new[] { "contratos", "fecha", "feriados", "umbralMesesFeriado" };
        public override string[] Produce => new[] { "contratos.feriado" };

        public override void Ejecutar(EstadoMundo estado)
        {
            Fecha hoy = estado.Fecha;
            Sociedad s = estado.Sociedad;
            ParametrosEscenario p = estado.Escenario.Parametros;
            bool laboral = estado.Escenario.EsDiaLaboral(hoy);

            for (int i = 0; i < s.ListaHabitantes.Count; i++)
            {
                Habitante h = s.ListaHabitantes[i];
                Contrato c = s.ContratoDe(h);
                if (c == null) continue;

                if (hoy.EsPrimerDiaDelMes && c.FeriadoAnio != hoy.Anio && c.FeriadoDiasRestantes == 0)
                {
                    long meses = c.FechaInicio.MesesCompletosHasta(hoy);
                    long dias = Feriado.DiasFeriado(p.UmbralMesesFeriado, meses, 0, false);
                    if (dias > 0)
                    {
                        Azar.Pcg32 azar = estado.Azar.Flujo(DominioFeriado, (ulong)h.Id, (ulong)hoy.Anio);
                        int sorteo = azar.Entero(100);
                        int mesPreferido = sorteo < 25 ? 1 : sorteo < 55 ? 2 : sorteo < 70 ? 7
                            : new[] { 3, 4, 5, 6, 8, 9, 10, 11, 12 }[(sorteo - 70) * 9 / 30];
                        int espera = azar.Entero(15);
                        if (hoy.Mes >= mesPreferido)
                        {
                            long progresivos = Feriado.DiasProgresivos(0, meses / 12);
                            c.FeriadoAnio = hoy.Anio;
                            c.FeriadoDiasRestantes = (int)dias;
                            h.DiasDeFeriado += (int)dias;
                            c.FeriadoDesdeTick = estado.Tick + espera;
                            estado.Registro.Registrar(TiposEvento.FeriadoConcedido, "", c.Id, dias, progresivos, c.FeriadoDesdeTick);
                            s.Anotar(h.Id, c.FeriadoDesdeTick, TipoHito.Feriado, dias, progresivos);
                        }
                    }
                }

                if (laboral && c.FeriadoDiasRestantes > 0 && estado.Tick >= c.FeriadoDesdeTick)
                {
                    c.FeriadoDiasRestantes--;
                    c.FeriadoUltimoTick = estado.Tick;
                }
            }
        }
    }
}
