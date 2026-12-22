using MuadDib.Motor.Azar;
using MuadDib.Motor.Dominio;
using MuadDib.Motor.Nucleo;
using MuadDib.Motor.Reglas;

namespace MuadDib.Motor.Paquetes
{
    // Capa económica: un modelo mínimo de producción, precios y demanda, para que el costo
    // de una regla legal llegue a los precios, al empleo y al consumo de las personas.
    // Es un modelo, no una medición: sus parámetros no están calibrados con datos.
    //
    //   trabajo → producción → inventario → ventas (hogares y Fisco) → caja de la empresa
    //   caja → sueldos, cotizaciones e impuestos → hogares, previsión y Fisco → ventas
    //   caja sobrante → retiros del dueño → ventas

    /// <summary>Venta de bienes de una empresa.</summary>
    internal static class Mercado
    {
        /// <summary>Peso de cada empresa en la elección de dónde comprar: su capacidad de producción.</summary>
        internal static long[] PesosAcumulados(Sociedad s)
        {
            var acumulado = new long[s.ListaEmpresas.Count];
            long suma = 0;
            for (int i = 0; i < acumulado.Length; i++)
            {
                suma += s.ListaEmpresas[i].ProduccionMesAnterior + 1;
                acumulado[i] = suma;
            }
            return acumulado;
        }

        /// <summary>
        /// Vende lo que alcance con el presupuesto y haya en bodega. Devuelve lo gastado;
        /// lo que el comprador quería y no había queda anotado como demanda insatisfecha.
        /// </summary>
        internal static long Vender(EstadoMundo estado, Empresa empresa, int cuentaComprador, long presupuesto, string concepto, out long unidades)
        {
            long pedidas = presupuesto / empresa.Precio;
            unidades = pedidas < empresa.Inventario ? pedidas : empresa.Inventario;
            empresa.DemandaInsatisfechaMes += pedidas - unidades;
            if (unidades <= 0) return 0;
            long monto = checked(unidades * empresa.Precio);
            estado.Libro.Transferir(cuentaComprador, empresa.Cuenta, monto, concepto);
            empresa.Inventario -= unidades;
            empresa.VentasMes += unidades;
            return monto;
        }
    }

    /// <summary>
    /// El primer día de cada mes, cada empresa mira cómo le fue el mes anterior y ajusta su
    /// precio y la dotación que busca:
    ///  · si el precio no cubre el costo laboral por unidad más un margen mínimo, lo sube;
    ///  · si le faltó mercadería para vender, sube el precio y busca una persona más;
    ///  · si le sobra inventario, baja el precio (sin perforar el margen) y reduce la planta.
    /// </summary>
    public sealed class PaquetePlanDeLaEmpresa : PaqueteReglas
    {
        public override string Id => "economia.plan-de-la-empresa";
        public override Capa Capa => Capa.Economica;
        public override string Fuente => "modelo";
        public override string[] Lee => new[] { "empresas.ventas", "empresas.inventario", "empresas.costoLaboral", "contratos" };
        public override string[] Produce => new[] { "empresas.precio", "empresas.plantaObjetivo" };

        public override void Ejecutar(EstadoMundo estado)
        {
            if (!estado.Fecha.EsPrimerDiaDelMes || estado.Tick == 0) return;
            Sociedad s = estado.Sociedad;
            ParametrosEscenario p = estado.Escenario.Parametros;
            s.CalcularDotaciones(out long[] _, out int[] dotacion);

            for (int i = 0; i < s.ListaEmpresas.Count; i++)
            {
                Empresa e = s.ListaEmpresas[i];
                long ventas = e.VentasMes, insatisfecha = e.DemandaInsatisfechaMes;
                if (e.ProduccionMes > 0) e.CostoUnitario = e.CostoLaboralMes / e.ProduccionMes;
                e.ProduccionMesAnterior = e.ProduccionMes;
                e.VentasMesAnterior = ventas;
                e.VentasTendencia = (2 * e.VentasTendencia + ventas) / 3;
                long tendencia = e.VentasTendencia;
                e.DemandaInsatisfechaMesAnterior = insatisfecha;
                e.ProduccionMes = e.VentasMes = e.DemandaInsatisfechaMes = e.CostoLaboralMes = 0;

                bool faltoMercaderia = insatisfecha * 20 > tendencia; // más del 5 % de lo que suele vender
                long piso = e.CostoUnitario * (100 + p.MargenMinimoPorCien) / 100;
                long paso = e.Precio * p.AjustePrecioMensualPorMil / 1000;
                if (paso < 1) paso = 1;
                long precio = e.Precio;
                if (precio < piso) precio += piso - precio < paso ? piso - precio : paso;
                else if (faltoMercaderia) precio += paso;
                else if (e.Inventario * 2 > tendencia * 3 && precio - paso >= piso) precio -= paso;
                if (precio != e.Precio)
                {
                    e.Precio = precio;
                    estado.Registro.Registrar(TiposEvento.PrecioCambiado, "", e.Id, precio);
                }

                int planta = e.PlantaObjetivo;
                if (faltoMercaderia && e.Inventario * 4 < tendencia && planta <= dotacion[i]) planta = dotacion[i] + 1;
                else if (e.Inventario > tendencia * 2 && dotacion[i] > 1 && planta >= dotacion[i]) planta = dotacion[i] - 1;
                if (planta != e.PlantaObjetivo)
                {
                    e.PlantaObjetivo = planta;
                    estado.Registro.Registrar(TiposEvento.PlantaCambiada, "", e.Id, planta);
                }
            }
        }
    }

    /// <summary>
    /// Gasto público: el primer día de cada mes el Fisco gasta lo recaudado comprando bienes
    /// a las empresas, y la previsión reparte lo cotizado entre quienes no tienen contrato.
    /// Cierra el circuito del dinero; no modela el Estado.
    /// </summary>
    public sealed class PaqueteGastoPublico : PaqueteReglas
    {
        public override string Id => "economia.gasto-publico";
        public override Capa Capa => Capa.Economica;
        public override string Fuente => "modelo";
        public override string[] Lee => new[] { "saldo.fisco", "saldo.prevision", "contratos", "empresas.precio", "empresas.inventario" };
        public override string[] Produce => new[] { "transferencias", "empresas.inventario" };

        public override void Ejecutar(EstadoMundo estado)
        {
            if (!estado.Fecha.EsPrimerDiaDelMes) return;
            Sociedad s = estado.Sociedad;

            Comprar(estado, s.CuentaFisco, "compras públicas");

            // Previsión: una prestación a quien no tiene contrato y, con el resto, compra
            // bienes y servicios para todos (salud, pensiones), igual que el Fisco.
            long prestacion = estado.Escenario.Parametros.IngresoMinimo * estado.Escenario.Parametros.PrestacionCesantiaPorCien / 100;
            for (int i = 0; i < s.ListaHabitantes.Count && prestacion > 0; i++)
            {
                Habitante h = s.ListaHabitantes[i];
                if (h.ContratoId >= 0 || !estado.Libro.PuedePagar(s.CuentaPrevision, prestacion)) continue;
                estado.Libro.Transferir(s.CuentaPrevision, h.Cuenta, prestacion, "prestaciones");
                h.Prestaciones += prestacion;
            }
            Comprar(estado, s.CuentaPrevision, "compras de la previsión");
        }

        /// <summary>Gasta todo el saldo de una cuenta pública en las empresas, en proporción a su capacidad.</summary>
        private static void Comprar(EstadoMundo estado, int cuenta, string concepto)
        {
            Sociedad s = estado.Sociedad;
            long saldo = estado.Libro.Saldo(cuenta);
            if (saldo <= 0) return;
            long[] acumulado = Mercado.PesosAcumulados(s);
            long total = acumulado[acumulado.Length - 1];
            long anterior = 0;
            for (int i = 0; i < acumulado.Length; i++)
            {
                // ⌊saldo · peso / total⌋ sin desbordar: saldo = q · total + r.
                long peso = acumulado[i] - anterior;
                long parte = checked(saldo / total * peso + saldo % total * peso / total);
                anterior = acumulado[i];
                Mercado.Vender(estado, s.ListaEmpresas[i], cuenta, parte, concepto, out long _);
            }
        }
    }

    /// <summary>
    /// Producción: cada día laboral, quien tiene contrato y no está de vacaciones trabaja
    /// un quinto de su jornada semanal y produce según su productividad por hora.
    /// </summary>
    public sealed class PaqueteProduccion : PaqueteReglas
    {
        public override string Id => "economia.produccion";
        public override Capa Capa => Capa.Economica;
        public override string Fuente => "modelo";
        public override string[] Lee => new[] { "contratos", "jornadaMaximaVigente", "feriados", "contratos.feriado", "recuperacionProductividadPorCien" };
        public override string[] Produce => new[] { "empresas.inventario", "habitantes.minutosTrabajados" };

        public override void Ejecutar(EstadoMundo estado)
        {
            Sociedad s = estado.Sociedad;
            ParametrosEscenario p = estado.Escenario.Parametros;
            bool laboral = estado.Escenario.EsDiaLaboral(estado.Fecha);

            for (int i = 0; i < s.ListaHabitantes.Count; i++)
            {
                Habitante h = s.ListaHabitantes[i];
                Contrato c = s.ContratoDe(h);
                if (c == null) continue;
                h.DiasConContrato++;
                if (!laboral || c.FeriadoUltimoTick == estado.Tick) continue;

                int jornada = c.JornadaSemanal < s.JornadaMaximaVigente ? c.JornadaSemanal : s.JornadaMaximaVigente;
                long minutos = jornada * 12; // un quinto de la semana, en minutos
                h.MinutosTrabajados += minutos;
                s.MinutosTrabajadosMes += minutos;
                Producir(s.ListaEmpresas[c.EmpresaId], c, MinutosEfectivos(c, jornada, minutos, p));
            }
        }

        /// <summary>
        /// Si la jornada bajó por ley desde que se celebró el contrato, una parte de los minutos
        /// perdidos se recupera con más producción por hora (supuesto del escenario).
        /// </summary>
        internal static long MinutosEfectivos(Contrato c, int jornada, long minutos, ParametrosEscenario p)
        {
            if (!c.JornadaCompleta || c.JornadaAlCelebrar <= jornada) return minutos;
            long deReferencia = minutos * c.JornadaAlCelebrar / jornada;
            return minutos + (deReferencia - minutos) * p.RecuperacionProductividadPorCien / 100;
        }

        internal static void Producir(Empresa e, Contrato c, long minutos)
        {
            e.ProduccionEnCurso = checked(e.ProduccionEnCurso + minutos * c.UnidadesPorMilHoras);
            long unidades = e.ProduccionEnCurso / 60000;
            e.ProduccionEnCurso -= unidades * 60000;
            e.Inventario += unidades;
            e.ProduccionMes += unidades;
        }
    }

    /// <summary>
    /// Consumo de los hogares: cada semana, cada habitante destina una fracción de su saldo
    /// a comprar bienes. Mira unas pocas empresas (más probablemente las más grandes) y
    /// compra en la más barata; si no le alcanza la mercadería, sigue con la siguiente.
    /// </summary>
    public sealed class PaqueteConsumoSemanal : PaqueteReglas
    {
        private static readonly ulong DominioConsumo = DominioAzar.De("economia.consumo");

        public override string Id => "economia.consumo-semanal";
        public override Capa Capa => Capa.Economica;
        public override string Fuente => "modelo";
        public override string[] Lee => new[] { "saldos", "empresas.precio", "empresas.inventario", "consumoSemanalPorMil" };
        public override string[] Produce => new[] { "transferencias", "empresas.inventario", "habitantes.consumo" };

        public override void Ejecutar(EstadoMundo estado)
        {
            if (estado.Tick % 7 != 0) return;
            Sociedad s = estado.Sociedad;
            ParametrosEscenario p = estado.Escenario.Parametros;
            long[] acumulado = Mercado.PesosAcumulados(s);
            long total = acumulado[acumulado.Length - 1];
            var candidatos = new int[p.CandidatosDeCompra];

            for (int i = 0; i < s.ListaHabitantes.Count; i++)
            {
                Habitante h = s.ListaHabitantes[i];
                long presupuesto = estado.Libro.Saldo(h.Cuenta) * p.ConsumoSemanalPorMil / 1000;
                if (presupuesto <= 0) continue;
                Pcg32 azar = estado.Azar.Flujo(DominioConsumo, (ulong)h.Id, (ulong)estado.Tick);
                for (int k = 0; k < candidatos.Length; k++)
                {
                    long r = azar.Rango(0, total - 1);
                    int empresa = 0;
                    while (acumulado[empresa] <= r) empresa++;
                    candidatos[k] = empresa;
                }
                // De la más barata a la más cara; a igual precio, en el orden en que salieron sorteadas.
                for (int a = 1; a < candidatos.Length; a++)
                    for (int b = a; b > 0 && s.ListaEmpresas[candidatos[b]].Precio < s.ListaEmpresas[candidatos[b - 1]].Precio; b--)
                    {
                        int t = candidatos[b];
                        candidatos[b] = candidatos[b - 1];
                        candidatos[b - 1] = t;
                    }

                bool compro = false;
                for (int k = 0; k < candidatos.Length && presupuesto > 0; k++)
                {
                    if (k > 0 && candidatos[k] == candidatos[k - 1]) continue;
                    long gasto = Mercado.Vender(estado, s.ListaEmpresas[candidatos[k]], h.Cuenta, presupuesto, "consumo", out long unidades);
                    if (unidades == 0) continue;
                    presupuesto -= gasto;
                    h.GastoConsumo += gasto;
                    h.UnidadesConsumidas += unidades;
                    s.GastoHogaresMes += gasto;
                    s.ConsumoRealMes += unidades;
                    if (!compro)
                    {
                        compro = true;
                        h.UltimaCompraTick = estado.Tick;
                        h.UltimaCompraEmpresaId = candidatos[k];
                    }
                    if (presupuesto < s.ListaEmpresas[candidatos[k]].Precio) break; // compró todo lo que quería
                }
            }
        }
    }

    /// <summary>
    /// Horas extraordinarias del mes: algunas esporádicas, más las que la empresa pide
    /// cuando durante el mes no tuvo mercadería para todos sus compradores.
    /// Tope del art. 31: 2 horas por día, sobre 21 días hábiles.
    /// </summary>
    public sealed class PaqueteHorasExtraDelMes : PaqueteReglas
    {
        private static readonly ulong DominioHoras = DominioAzar.De("economia.horas-extra");
        internal const int DiasHabilesPorMes = 21;

        public override string Id => "economia.horas-extra";
        public override Capa Capa => Capa.Economica;
        public override string Fuente => "modelo; tope diario de LeyesChile/Trabajo/HorasExtra.lean";
        public override string[] Lee => new[] { "contratos", "empresas.demandaInsatisfecha", "empresas.inventario" };
        public override string[] Produce => new[] { "contratos.minutosExtraMes", "empresas.inventario" };

        public override void Ejecutar(EstadoMundo estado)
        {
            if (!estado.Fecha.EsUltimoDiaDelMes) return;
            Sociedad s = estado.Sociedad;
            ParametrosEscenario p = estado.Escenario.Parametros;
            long tope = (long)Legal.HorasExtra.ExtraDiariaMax * DiasHabilesPorMes;

            // Minutos por trabajador a jornada completa que cada empresa necesita para reponer lo que le faltó.
            var capacidad = new long[s.ListaEmpresas.Count]; // unidades por mil horas, sumadas
            for (int i = 0; i < s.ListaHabitantes.Count; i++)
            {
                Contrato c = s.ContratoDe(s.ListaHabitantes[i]);
                if (c != null && c.JornadaCompleta) capacidad[c.EmpresaId] += c.UnidadesPorMilHoras;
            }
            var porDemanda = new long[capacidad.Length];
            for (int e = 0; e < capacidad.Length; e++)
            {
                Empresa empresa = s.ListaEmpresas[e];
                long faltante = empresa.DemandaInsatisfechaMes - empresa.Inventario;
                if (faltante <= 0 || capacidad[e] == 0) continue;
                long minutos = faltante * 60000 / capacidad[e] / 30 * 30;
                porDemanda[e] = minutos < p.MaxHorasExtraPorDemanda * 60 ? minutos : p.MaxHorasExtraPorDemanda * 60;
            }

            for (int i = 0; i < s.ListaHabitantes.Count; i++)
            {
                Habitante h = s.ListaHabitantes[i];
                Contrato c = s.ContratoDe(h);
                if (c == null) continue;
                Pcg32 azar = estado.Azar.Flujo(DominioHoras, (ulong)h.Id, (ulong)estado.Tick);

                long minutos = 0;
                if (azar.Ocurre((uint)p.ProbHorasExtraPorMil, 1000))
                    minutos = azar.Rango(1, p.MaxHorasExtraEsporadicas * 2) * 30;
                bool sinRecargo = azar.Ocurre((uint)p.ProbHorasExtraSinRecargoPorMil, 1000);
                if (c.JornadaCompleta) minutos += porDemanda[c.EmpresaId];
                if (minutos > tope) minutos = tope;

                c.MinutosExtraMes = minutos;
                c.ExtraSinRecargoMes = sinRecargo && minutos > 0;
                if (minutos == 0) continue;
                h.MinutosTrabajados += minutos;
                s.MinutosTrabajadosMes += minutos;
                PaqueteProduccion.Producir(s.ListaEmpresas[c.EmpresaId], c, minutos);
            }
        }
    }

    /// <summary>
    /// Utilidades: el último día del mes, el dueño retira una parte de la caja que excede
    /// lo que la empresa guarda para operar (cinco meses de sueldos más un capital fijo).
    /// No modela impuestos a las utilidades.
    /// </summary>
    public sealed class PaqueteRetiroDeUtilidades : PaqueteReglas
    {
        internal const long CapitalDeTrabajo = 20000000;
        internal const long MesesDeSueldosEnCaja = 5;

        public override string Id => "economia.retiro-de-utilidades";
        public override Capa Capa => Capa.Economica;
        public override string Fuente => "modelo";
        public override string[] Lee => new[] { "saldos", "obligaciones", "contratos" };
        public override string[] Produce => new[] { "transferencias" };

        public override void Ejecutar(EstadoMundo estado)
        {
            if (!estado.Fecha.EsUltimoDiaDelMes) return;
            Sociedad s = estado.Sociedad;
            ParametrosEscenario p = estado.Escenario.Parametros;
            s.CalcularDotaciones(out long[] masa, out int[] _);
            long[] deuda = s.DeudaPorEmpresa();
            for (int e = 0; e < s.ListaEmpresas.Count; e++)
            {
                Empresa empresa = s.ListaEmpresas[e];
                if (empresa.DuenoId < 0) continue;
                long sobrante = estado.Libro.Saldo(empresa.Cuenta) - deuda[e] - MesesDeSueldosEnCaja * masa[e] - CapitalDeTrabajo;
                long retiro = sobrante * p.RetiroDeExcedentePorCien / 100;
                if (retiro <= 0) continue;
                Habitante dueno = s.ListaHabitantes[empresa.DuenoId];
                estado.Libro.Transferir(empresa.Cuenta, dueno.Cuenta, retiro, "retiro de utilidades");
                dueno.Retiros += retiro;
                s.RetirosMes += retiro;
            }
        }
    }
}
