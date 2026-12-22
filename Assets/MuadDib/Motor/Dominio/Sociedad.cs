using System.Collections.Generic;
using MuadDib.Motor.Eventos;
using MuadDib.Motor.Legal;
using MuadDib.Motor.Tiempo;

namespace MuadDib.Motor.Dominio
{
    public enum TipoContrato
    {
        Indefinido,
        PlazoFijo
    }

    public sealed class Habitante
    {
        public int Id { get; internal set; }
        public string Nombre { get; internal set; } = "";
        public Fecha FechaNacimiento { get; internal set; }
        /// <summary>Cuenta en el libro mayor.</summary>
        public int Cuenta { get; internal set; }
        /// <summary>Gerente o persona con título profesional o técnico (art. 159 n.º 4).</summary>
        public bool Profesional { get; internal set; }
        /// <summary>Contrato vigente, o -1 si no tiene.</summary>
        public int ContratoId { get; internal set; } = -1;
        /// <summary>Lugar del mapa donde vive.</summary>
        public int ViviendaId { get; internal set; } = -1;
        /// <summary>Tick de su última compra, o -1.</summary>
        public int UltimaCompraTick { get; internal set; } = -1;
        /// <summary>Empresa a la que le compró esa vez.</summary>
        public int UltimaCompraEmpresaId { get; internal set; } = -1;
        /// <summary>Sueldo base con que partió la corrida (0 si partió sin contrato).</summary>
        public long SueldoInicial { get; internal set; }
        public bool JornadaParcialInicial { get; internal set; }
        /// <summary>Empresa de la que es dueño, o -1.</summary>
        public int EmpresaPropiaId { get; internal set; } = -1;

        // Acumulados de toda la corrida, para medir el impacto de un escenario en cada persona.
        /// <summary>Sueldos líquidos devengados, en pesos.</summary>
        public long IngresoLiquido { get; internal set; }
        /// <summary>Indemnizaciones de sus finiquitos, en pesos.</summary>
        public long Indemnizaciones { get; internal set; }
        /// <summary>Prestaciones recibidas mientras no tenía contrato, en pesos.</summary>
        public long Prestaciones { get; internal set; }
        /// <summary>Utilidades retiradas de su empresa, en pesos.</summary>
        public long Retiros { get; internal set; }
        /// <summary>Pesos gastados en consumo.</summary>
        public long GastoConsumo { get; internal set; }
        /// <summary>Unidades de bienes compradas: su consumo real.</summary>
        public long UnidadesConsumidas { get; internal set; }
        /// <summary>Minutos trabajados, ordinarios y extraordinarios.</summary>
        public long MinutosTrabajados { get; internal set; }
        public int DiasConContrato { get; internal set; }
        public int DiasDeFeriado { get; internal set; }
    }

    public sealed class Empresa
    {
        public int Id { get; internal set; }
        public string Nombre { get; internal set; } = "";
        public int Cuenta { get; internal set; }
        /// <summary>Dotación que la empresa quiere tener.</summary>
        public int PlantaObjetivo { get; internal set; }
        /// <summary>Sueldo de referencia de la empresa para una jornada completa, en pesos.</summary>
        public long NivelSueldo { get; internal set; }
        /// <summary>Lugar del mapa donde funciona.</summary>
        public int LugarId { get; internal set; } = -1;
        /// <summary>Habitante dueño, que retira las utilidades.</summary>
        public int DuenoId { get; internal set; } = -1;

        // --- Producción y ventas (capa económica) ---
        /// <summary>Precio de venta, en pesos por unidad.</summary>
        public long Precio { get; internal set; }
        /// <summary>Unidades producidas y aún no vendidas.</summary>
        public long Inventario { get; internal set; }
        /// <summary>Producción en curso que aún no completa una unidad (minutos × unidades por mil horas).</summary>
        internal long ProduccionEnCurso;
        /// <summary>Costo laboral por unidad del último mes con producción, en pesos.</summary>
        public long CostoUnitario { get; internal set; }
        public long ProduccionMes { get; internal set; }
        public long VentasMes { get; internal set; }
        /// <summary>Unidades que le quisieron comprar este mes y no tenía.</summary>
        public long DemandaInsatisfechaMes { get; internal set; }
        public long CostoLaboralMes { get; internal set; }
        public long ProduccionMesAnterior { get; internal set; }
        public long VentasMesAnterior { get; internal set; }
        /// <summary>Ventas mensuales suavizadas: los meses traen cuatro o cinco semanas de compras.</summary>
        public long VentasTendencia { get; internal set; }
        public long DemandaInsatisfechaMesAnterior { get; internal set; }
    }

    public sealed class Contrato
    {
        public int Id { get; internal set; }
        public int EmpresaId { get; internal set; }
        public int HabitanteId { get; internal set; }
        public TipoContrato Tipo { get; internal set; }
        public Fecha FechaInicio { get; internal set; }
        /// <summary>Último día del plazo; solo tiene sentido si el contrato es a plazo fijo.</summary>
        public Fecha FechaTermino { get; internal set; }
        /// <summary>Duración en meses del plazo en curso; solo si el contrato es a plazo fijo.</summary>
        public int MesesPlazo { get; internal set; }
        public int Renovaciones { get; internal set; }
        /// <summary>Sueldo base mensual, en pesos.</summary>
        public long SueldoBase { get; internal set; }
        /// <summary>Horas semanales pactadas.</summary>
        public int JornadaSemanal { get; internal set; }
        /// <summary>Contratado a jornada completa: su jornada sigue al máximo legal vigente.</summary>
        public bool JornadaCompleta { get; internal set; }
        public bool Vigente { get; internal set; }
        /// <summary>Minutos extraordinarios trabajados en el mes en curso.</summary>
        public long MinutosExtraMes { get; internal set; }
        /// <summary>La empresa pagará las horas extra de este mes sin el recargo (incumplimiento).</summary>
        public bool ExtraSinRecargoMes { get; internal set; }
        /// <summary>Año calendario del último feriado anual concedido (0 si ninguno).</summary>
        public int FeriadoAnio { get; internal set; }
        /// <summary>Tick en que empieza el feriado concedido.</summary>
        public int FeriadoDesdeTick { get; internal set; }
        /// <summary>Días hábiles de feriado que aún no se han tomado.</summary>
        public int FeriadoDiasRestantes { get; internal set; }
        /// <summary>Último tick en que tomó un día de feriado.</summary>
        public int FeriadoUltimoTick { get; internal set; } = -1;
        /// <summary>Unidades que produce por cada mil horas de trabajo.</summary>
        public long UnidadesPorMilHoras { get; internal set; }
        /// <summary>Horas semanales pactadas al celebrarse.</summary>
        public int JornadaAlCelebrar { get; internal set; }
        /// <summary>Último día trabajado, si el contrato terminó.</summary>
        public Fecha FechaFin { get; internal set; }
        public Causal CausalFin { get; internal set; }
    }

    /// <summary>Liquidación mensual de remuneraciones emitida por una empresa.</summary>
    public sealed class Liquidacion
    {
        public int Id { get; internal set; }
        public int ContratoId { get; internal set; }
        public int EmpresaId { get; internal set; }
        public int HabitanteId { get; internal set; }
        public int Anio { get; internal set; }
        public int Mes { get; internal set; }
        /// <summary>Hechos y montos declarados, en la forma que revisa el validador.</summary>
        public HechosLiquidacion Hechos { get; internal set; }
        public long Imponible { get; internal set; }
        public long Liquido { get; internal set; }
    }

    /// <summary>Finiquito emitido al terminar un contrato.</summary>
    public sealed class Finiquito
    {
        public int Id { get; internal set; }
        public int ContratoId { get; internal set; }
        public int EmpresaId { get; internal set; }
        public int HabitanteId { get; internal set; }
        public HechosFiniquito Hechos { get; internal set; }
        /// <summary>Recargo del art. 168, si un tribunal declaró injustificado el despido.</summary>
        public long Recargo { get; internal set; }
        /// <summary>Indemnización por años de servicio + sustitutiva del aviso + recargo.</summary>
        public long Total { get; internal set; }
        /// <summary>Tick en que se otorga y se pone el pago a disposición.</summary>
        public int TickOtorgamiento { get; internal set; }
        public bool Otorgado { get; internal set; }
        public bool Auditado { get; internal set; }
    }

    public enum TipoObligacion
    {
        Sueldo,
        Cotizacion,
        Impuesto,
        Finiquito
    }

    /// <summary>
    /// Un pago que se debe. Si el deudor no tiene fondos, la obligación queda pendiente
    /// y se paga cuando los tenga: la insolvencia nunca se resuelve creando dinero.
    /// </summary>
    public sealed class Obligacion
    {
        public int Id { get; internal set; }
        public TipoObligacion Tipo { get; internal set; }
        public int CuentaDeudor { get; internal set; }
        public int CuentaAcreedor { get; internal set; }
        public long Monto { get; internal set; }
        public int ContratoId { get; internal set; }
        public int EmpresaId { get; internal set; }
        public int TickOrigen { get; internal set; }
        public bool Pagada { get; internal set; }
    }

    /// <summary>Decisión de poner término a un contrato, antes de emitirse el finiquito.</summary>
    public sealed class DecisionTermino
    {
        public int ContratoId { get; internal set; }
        public Causal Causal { get; internal set; }
        public bool ConAvisoPrevio { get; internal set; }
        public bool DeclaradoInjustificado { get; internal set; }
        public bool SinMotivoPlausible { get; internal set; }
        /// <summary>Días hábiles que la empresa tardará en otorgar el finiquito.</summary>
        public int DiasHabilesHastaOtorgar { get; internal set; }
    }

    public enum TipoDocumento
    {
        Liquidacion,
        Finiquito
    }

    /// <summary>Inconsistencia detectada por el auditor en un documento.</summary>
    public sealed class Hallazgo
    {
        public int Tick { get; internal set; }
        public TipoDocumento Documento { get; internal set; }
        public int DocumentoId { get; internal set; }
        public Observacion Observacion { get; internal set; }
    }

    public enum TipoHito
    {
        /// <summary>A = contrato, B = 1 si se celebró a plazo fijo.</summary>
        ContratoCelebrado,
        /// <summary>A = contrato, B = horas semanales.</summary>
        JornadaAdecuada,
        /// <summary>A = contrato, B = sueldo nuevo.</summary>
        SueldoAdecuado,
        /// <summary>A = contrato, B = sueldo nuevo, por el reajuste anual.</summary>
        SueldoReajustado,
        /// <summary>A = contrato, B = clave de la nueva fecha de término.</summary>
        ContratoRenovado,
        /// <summary>A = contrato.</summary>
        ContratoTransformado,
        /// <summary>A = días hábiles, B = de ellos, progresivos.</summary>
        Feriado,
        /// <summary>A = finiquito.</summary>
        ContratoTerminado,
        /// <summary>A = finiquito.</summary>
        FiniquitoOtorgado,
        /// <summary>A = índice del hallazgo.</summary>
        Hallazgo
    }

    /// <summary>
    /// Un hecho en la vida de un habitante. Guarda solo referencias; el texto que lo
    /// explica lo arma <see cref="Explicador"/> a partir de los documentos.
    /// </summary>
    public readonly struct Hito
    {
        /// <summary>Día en que ocurrió, relativo al inicio de la corrida (negativo: antes del inicio).</summary>
        public int Tick { get; }
        public TipoHito Tipo { get; }
        public long A { get; }
        public long B { get; }

        public Hito(int tick, TipoHito tipo, long a, long b)
        {
            Tick = tick;
            Tipo = tipo;
            A = a;
            B = b;
        }
    }

    /// <summary>Resumen de un mes simulado.</summary>
    public sealed class EstadisticasMes
    {
        public int Anio { get; internal set; }
        public int Mes { get; internal set; }
        public int JornadaMaxima { get; internal set; }
        public int Empleados { get; internal set; }
        public int Desempleados { get; internal set; }
        public int ContratosPlazoFijo { get; internal set; }
        public int Contrataciones { get; internal set; }
        public int Liquidaciones { get; internal set; }
        public long MasaImponible { get; internal set; }
        public long SueldosLiquidos { get; internal set; }
        public long MinutosExtra { get; internal set; }
        public long PagoHorasExtra { get; internal set; }
        public long Gratificaciones { get; internal set; }
        public long Cotizaciones { get; internal set; }
        public long Impuestos { get; internal set; }
        public int Terminos { get; internal set; }
        public int DespidosArt161 { get; internal set; }
        public int DespidosArt160 { get; internal set; }
        public int Renuncias { get; internal set; }
        public int VencimientosDePlazo { get; internal set; }
        public long Indemnizaciones { get; internal set; }
        public int Hallazgos { get; internal set; }
        public long DeudaPendiente { get; internal set; }
        public long SaldoEmpresas { get; internal set; }
        public long SaldoHabitantes { get; internal set; }
        // --- Economía real ---
        /// <summary>Unidades producidas.</summary>
        public long Produccion { get; internal set; }
        /// <summary>Unidades vendidas, a hogares y al Fisco.</summary>
        public long Ventas { get; internal set; }
        /// <summary>Unidades compradas por los hogares: consumo real.</summary>
        public long ConsumoReal { get; internal set; }
        public long GastoHogares { get; internal set; }
        public long DemandaInsatisfecha { get; internal set; }
        public long Inventario { get; internal set; }
        /// <summary>Índice de precios, base 1000 = precio de referencia del escenario.</summary>
        public long IndicePrecios { get; internal set; }
        /// <summary>Utilidades retiradas por los dueños.</summary>
        public long Retiros { get; internal set; }
        public long MinutosTrabajados { get; internal set; }
    }

    /// <summary>
    /// Las entidades del mundo. Todas las colecciones son listas indexadas por un
    /// identificador correlativo y se recorren en ese orden.
    /// </summary>
    public sealed class Sociedad
    {
        internal readonly List<Habitante> ListaHabitantes = new List<Habitante>();
        internal readonly List<Empresa> ListaEmpresas = new List<Empresa>();
        internal readonly List<Contrato> ListaContratos = new List<Contrato>();
        internal readonly List<Liquidacion> ListaLiquidaciones = new List<Liquidacion>();
        internal readonly List<Finiquito> ListaFiniquitos = new List<Finiquito>();
        internal readonly List<Obligacion> ListaObligaciones = new List<Obligacion>();
        internal readonly List<Hallazgo> ListaHallazgos = new List<Hallazgo>();
        internal readonly List<EstadisticasMes> ListaMeses = new List<EstadisticasMes>();
        // Acumulados del mes en curso (los cierra PaqueteEstadisticas).
        internal long ConsumoRealMes, GastoHogaresMes, RetirosMes, MinutosTrabajadosMes;
        /// <summary>Historia de cada habitante, por identificador.</summary>
        internal readonly List<List<Hito>> HitosPorHabitante = new List<List<Hito>>();

        /// <summary>Identificadores de las obligaciones impagas, en orden de antigüedad.</summary>
        internal List<int> ObligacionesPendientes = new List<int>();
        /// <summary>Finiquitos emitidos que aún no llegan a su fecha de otorgamiento.</summary>
        internal List<int> FiniquitosPorOtorgar = new List<int>();
        /// <summary>Términos decididos este tick, a la espera de su finiquito.</summary>
        internal readonly List<DecisionTermino> TerminosDecididos = new List<DecisionTermino>();

        // Marcas de hasta dónde llegó el último cierre de mes.
        internal int ContratosContados;
        internal int LiquidacionesContadas;
        internal int LiquidacionesAuditadas;
        internal int FiniquitosContados;
        internal int HallazgosContados;

        public IReadOnlyList<Habitante> Habitantes => ListaHabitantes;
        public IReadOnlyList<Empresa> Empresas => ListaEmpresas;
        public IReadOnlyList<Contrato> Contratos => ListaContratos;
        public IReadOnlyList<Liquidacion> Liquidaciones => ListaLiquidaciones;
        public IReadOnlyList<Finiquito> Finiquitos => ListaFiniquitos;
        public IReadOnlyList<Obligacion> Obligaciones => ListaObligaciones;
        public IReadOnlyList<Hallazgo> Hallazgos => ListaHallazgos;
        public IReadOnlyList<EstadisticasMes> Meses => ListaMeses;

        /// <summary>Geografía: lugares, calles y rutas.</summary>
        public Mapa Mapa { get; internal set; }

        /// <summary>Cuenta del Fisco (recibe el impuesto único).</summary>
        public int CuentaFisco { get; internal set; } = -1;
        /// <summary>Cuenta de las instituciones de previsión (recibe las cotizaciones).</summary>
        public int CuentaPrevision { get; internal set; } = -1;

        /// <summary>Jornada ordinaria máxima semanal vigente hoy, en horas. La fijan los paquetes legales.</summary>
        public int JornadaMaximaVigente { get; internal set; }

        /// <summary>Historia del habitante, en el orden en que se anotó.</summary>
        public IReadOnlyList<Hito> HitosDe(int habitanteId) => HitosPorHabitante[habitanteId];

        internal void Anotar(int habitanteId, int tick, TipoHito tipo, long a = 0, long b = 0)
        {
            HitosPorHabitante[habitanteId].Add(new Hito(tick, tipo, a, b));
        }

        /// <summary>¿Está el habitante haciendo uso de su feriado anual en ese tick?</summary>
        public bool DeFeriado(Habitante h, int tick)
        {
            Contrato c = ContratoDe(h);
            return c != null && c.FeriadoDiasRestantes > 0 && tick >= c.FeriadoDesdeTick;
        }

        /// <summary>Contrato vigente del habitante, o null.</summary>
        public Contrato ContratoDe(Habitante h) => h.ContratoId < 0 ? null : ListaContratos[h.ContratoId];

        /// <summary>Masa salarial (suma de sueldos base) y dotación de cada empresa.</summary>
        internal void CalcularDotaciones(out long[] masa, out int[] empleados)
        {
            masa = new long[ListaEmpresas.Count];
            empleados = new int[ListaEmpresas.Count];
            for (int i = 0; i < ListaHabitantes.Count; i++)
            {
                Contrato c = ContratoDe(ListaHabitantes[i]);
                if (c == null) continue;
                masa[c.EmpresaId] += c.SueldoBase;
                empleados[c.EmpresaId]++;
            }
        }

        /// <summary>Deuda impaga de cada empresa.</summary>
        internal long[] DeudaPorEmpresa()
        {
            var deuda = new long[ListaEmpresas.Count];
            for (int i = 0; i < ObligacionesPendientes.Count; i++)
            {
                Obligacion o = ListaObligaciones[ObligacionesPendientes[i]];
                if (o.EmpresaId >= 0) deuda[o.EmpresaId] += o.Monto;
            }
            return deuda;
        }

        internal Obligacion Deber(TipoObligacion tipo, int deudor, int acreedor, long monto, int contratoId, int empresaId, int tick)
        {
            var o = new Obligacion
            {
                Id = ListaObligaciones.Count, Tipo = tipo, CuentaDeudor = deudor, CuentaAcreedor = acreedor,
                Monto = monto, ContratoId = contratoId, EmpresaId = empresaId, TickOrigen = tick
            };
            ListaObligaciones.Add(o);
            ObligacionesPendientes.Add(o.Id);
            return o;
        }

        internal void AgregarA(ref Huella h)
        {
            h.Agregar((long)JornadaMaximaVigente);
            h.Agregar((long)ListaHabitantes.Count);
            for (int i = 0; i < ListaHabitantes.Count; i++) h.Agregar((long)ListaHabitantes[i].ContratoId);
            h.Agregar((long)ListaContratos.Count);
            for (int i = 0; i < ListaContratos.Count; i++)
            {
                Contrato c = ListaContratos[i];
                h.Agregar(c.Vigente ? 1L : 0L);
                h.Agregar((long)c.Tipo);
                h.Agregar(c.SueldoBase);
                h.Agregar((long)c.JornadaSemanal);
                h.Agregar((long)c.Renovaciones);
            }
            h.Agregar((long)ListaLiquidaciones.Count);
            h.Agregar((long)ListaFiniquitos.Count);
            h.Agregar((long)ListaHallazgos.Count);
            h.Agregar((long)ObligacionesPendientes.Count);
            for (int i = 0; i < ListaEmpresas.Count; i++)
            {
                Empresa e = ListaEmpresas[i];
                h.Agregar(e.Precio);
                h.Agregar(e.Inventario);
                h.Agregar((long)e.PlantaObjetivo);
            }
        }
    }
}
