using System.Collections.Generic;
using MuadDib.Motor.Dominio;
using MuadDib.Motor.Nucleo;
using MuadDib.Motor.Reglas;
using MuadDib.Motor.Tiempo;

namespace MuadDib.Motor.Paquetes
{
    /// <summary>
    /// Pagos: otorga los finiquitos que llegan a su fecha y paga, en orden de antigüedad,
    /// las obligaciones que el deudor puede cubrir. Lo que no se puede pagar queda pendiente.
    /// </summary>
    public sealed class PaqueteCobranza : PaqueteReglas
    {
        public override string Id => "nucleo.cobranza";
        public override Capa Capa => Capa.Nucleo;
        public override string Fuente => "motor";
        public override string[] Lee => new[] { "obligaciones", "finiquitos", "saldos" };
        public override string[] Produce => new[] { "transferencias", "finiquitos.otorgado" };

        public override void Ejecutar(EstadoMundo estado)
        {
            Sociedad s = estado.Sociedad;

            if (s.FiniquitosPorOtorgar.Count > 0)
            {
                var siguen = new List<int>();
                for (int i = 0; i < s.FiniquitosPorOtorgar.Count; i++)
                {
                    Finiquito f = s.ListaFiniquitos[s.FiniquitosPorOtorgar[i]];
                    if (f.TickOtorgamiento > estado.Tick) { siguen.Add(f.Id); continue; }
                    f.Otorgado = true;
                    estado.Registro.Registrar(TiposEvento.FiniquitoOtorgado, "", f.Id, f.Total);
                    s.Anotar(f.HabitanteId, estado.Tick, TipoHito.FiniquitoOtorgado, f.Id);
                    s.ListaHabitantes[f.HabitanteId].Indemnizaciones += f.Total;
                    s.ListaEmpresas[f.EmpresaId].CostoLaboralMes += f.Total;
                    if (f.Total > 0)
                        s.Deber(TipoObligacion.Finiquito, s.ListaEmpresas[f.EmpresaId].Cuenta,
                            s.ListaHabitantes[f.HabitanteId].Cuenta, f.Total, f.ContratoId, f.EmpresaId, estado.Tick);
                }
                s.FiniquitosPorOtorgar = siguen;
            }

            if (s.ObligacionesPendientes.Count > 0)
            {
                var impagas = new List<int>();
                for (int i = 0; i < s.ObligacionesPendientes.Count; i++)
                {
                    Obligacion o = s.ListaObligaciones[s.ObligacionesPendientes[i]];
                    if (estado.Libro.PuedePagar(o.CuentaDeudor, o.Monto))
                    {
                        estado.Libro.Transferir(o.CuentaDeudor, o.CuentaAcreedor, o.Monto, o.Tipo.ToString());
                        o.Pagada = true;
                    }
                    else impagas.Add(o.Id);
                }
                s.ObligacionesPendientes = impagas;
            }
        }
    }

    /// <summary>Cierre de mes: resume lo ocurrido en <see cref="EstadisticasMes"/>.</summary>
    public sealed class PaqueteEstadisticas : PaqueteReglas
    {
        public override string Id => "nucleo.estadisticas";
        public override Capa Capa => Capa.Nucleo;
        public override string Fuente => "motor";
        public override string[] Lee => new[] { "todo" };
        public override string[] Produce => new[] { "meses" };

        public override void Ejecutar(EstadoMundo estado)
        {
            Fecha hoy = estado.Fecha;
            if (!hoy.EsUltimoDiaDelMes) return;
            Sociedad s = estado.Sociedad;
            var m = new EstadisticasMes { Anio = hoy.Anio, Mes = hoy.Mes, JornadaMaxima = s.JornadaMaximaVigente };

            for (int i = 0; i < s.ListaHabitantes.Count; i++)
            {
                Habitante h = s.ListaHabitantes[i];
                m.SaldoHabitantes += estado.Libro.Saldo(h.Cuenta);
                Contrato c = s.ContratoDe(h);
                if (c == null) { m.Desempleados++; continue; }
                m.Empleados++;
                if (c.Tipo == TipoContrato.PlazoFijo) m.ContratosPlazoFijo++;
            }
            long pesoPrecios = 0, sumaPrecios = 0;
            for (int i = 0; i < s.ListaEmpresas.Count; i++)
            {
                Empresa e = s.ListaEmpresas[i];
                m.SaldoEmpresas += estado.Libro.Saldo(e.Cuenta);
                m.Produccion += e.ProduccionMes;
                m.Ventas += e.VentasMes;
                m.DemandaInsatisfecha += e.DemandaInsatisfechaMes;
                m.Inventario += e.Inventario;
                // Índice de precios: promedio ponderado por la capacidad de cada empresa.
                long peso = e.ProduccionMesAnterior + 1;
                pesoPrecios += peso;
                sumaPrecios = checked(sumaPrecios + e.Precio * peso);
            }
            m.IndicePrecios = sumaPrecios / pesoPrecios * 1000 / estado.Escenario.Parametros.PrecioReferencia;
            m.ConsumoReal = s.ConsumoRealMes;
            m.GastoHogares = s.GastoHogaresMes;
            m.Retiros = s.RetirosMes;
            m.MinutosTrabajados = s.MinutosTrabajadosMes;
            s.ConsumoRealMes = s.GastoHogaresMes = s.RetirosMes = s.MinutosTrabajadosMes = 0;

            if (estado.Tick >= hoy.Dia) // el primer mes no cuenta como contrataciones la dotación inicial
                m.Contrataciones = s.ListaContratos.Count - s.ContratosContados;
            s.ContratosContados = s.ListaContratos.Count;

            for (int i = s.LiquidacionesContadas; i < s.ListaLiquidaciones.Count; i++)
            {
                Liquidacion l = s.ListaLiquidaciones[i];
                m.Liquidaciones++;
                m.MasaImponible += l.Imponible;
                m.SueldosLiquidos += l.Liquido;
                m.MinutosExtra += l.Hechos.MinutosExtra;
                m.PagoHorasExtra += l.Hechos.PagoExtraDeclarado;
                m.Gratificaciones += l.Hechos.GratificacionDeclarada;
                m.Cotizaciones += l.Hechos.CotizacionesObligatorias;
                m.Impuestos += l.Hechos.ImpuestoDeclarado;
            }
            s.LiquidacionesContadas = s.ListaLiquidaciones.Count;

            for (int i = s.FiniquitosContados; i < s.ListaFiniquitos.Count; i++)
            {
                Finiquito f = s.ListaFiniquitos[i];
                m.Terminos++;
                m.Indemnizaciones += f.Total;
                Legal.Causal causal = f.Hechos.Despido.Causal;
                if (causal.EsArt161) m.DespidosArt161++;
                else if (causal.Tipo == Legal.TipoCausal.Art160) m.DespidosArt160++;
                else if (causal.Tipo == Legal.TipoCausal.Art159 && causal.Numeral == 2) m.Renuncias++;
                else if (causal.Tipo == Legal.TipoCausal.Art159 && causal.Numeral == 4) m.VencimientosDePlazo++;
            }
            s.FiniquitosContados = s.ListaFiniquitos.Count;

            m.Hallazgos = s.ListaHallazgos.Count - s.HallazgosContados;
            s.HallazgosContados = s.ListaHallazgos.Count;

            for (int i = 0; i < s.ObligacionesPendientes.Count; i++)
                m.DeudaPendiente += s.ListaObligaciones[s.ObligacionesPendientes[i]].Monto;

            s.ListaMeses.Add(m);
            estado.Registro.Registrar(TiposEvento.CierreDeMes, "",
                hoy.Anio * 100 + hoy.Mes, m.Empleados, m.Liquidaciones, m.MasaImponible, m.Impuestos, m.Terminos, m.Indemnizaciones, m.Hallazgos);
        }
    }
}
