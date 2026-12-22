using System;
using System.Collections.Generic;
using MuadDib.Motor.Eventos;

namespace MuadDib.Motor.Dinero
{
    /// <summary>
    /// Todas las cuentas de dinero del mundo, en pesos enteros.
    ///
    /// Invariante de conservación: la suma de los saldos es siempre igual al total
    /// emitido. La única operación que crea dinero es <see cref="Emitir"/> (dotación
    /// inicial del escenario); todo lo demás son transferencias entre cuentas, que no
    /// crean ni destruyen. Sueldos, impuestos, indemnizaciones y finiquitos deben
    /// pasar por <see cref="Transferir"/>.
    /// </summary>
    public sealed class LibroMayor
    {
        public const string EventoEmision = "dinero.emision";
        public const string EventoTransferencia = "dinero.transferencia";

        private readonly List<long> _saldos = new List<long>();
        private readonly RegistroEventos _registro;

        public LibroMayor(RegistroEventos registro)
        {
            _registro = registro ?? throw new ArgumentNullException(nameof(registro));
        }

        public int CantidadCuentas => _saldos.Count;

        /// <summary>Pesos puestos en circulación desde el inicio.</summary>
        public long TotalEmitido { get; private set; }

        /// <summary>Abre una cuenta con saldo cero y devuelve su identificador (correlativo).</summary>
        public int AbrirCuenta()
        {
            _saldos.Add(0L);
            return _saldos.Count - 1;
        }

        public long Saldo(int cuenta) => _saldos[cuenta];

        /// <summary>Pone dinero nuevo en una cuenta. Solo para la dotación inicial de un escenario.</summary>
        public void Emitir(int cuenta, long monto, string concepto)
        {
            if (monto <= 0) throw new ArgumentOutOfRangeException(nameof(monto), "El monto debe ser positivo.");
            _saldos[cuenta] = checked(_saldos[cuenta] + monto);
            TotalEmitido = checked(TotalEmitido + monto);
            _registro.Registrar(EventoEmision, concepto, cuenta, monto);
        }

        public bool PuedePagar(int cuenta, long monto) => monto >= 0 && _saldos[cuenta] >= monto;

        /// <summary>
        /// Mueve <paramref name="monto"/> pesos de una cuenta a otra. Falla si el origen
        /// no tiene fondos: quien paga debe consultar antes <see cref="PuedePagar"/> y
        /// decidir qué hacer (la insolvencia es un hecho del modelo, no un saldo negativo).
        /// </summary>
        public void Transferir(int origen, int destino, long monto, string concepto)
        {
            if (monto <= 0) throw new ArgumentOutOfRangeException(nameof(monto), "El monto debe ser positivo.");
            if (origen == destino) throw new ArgumentException("El origen y el destino deben ser cuentas distintas.");
            long saldoOrigen = _saldos[origen];
            long saldoDestino = _saldos[destino];
            if (saldoOrigen < monto)
                throw new InvalidOperationException("Fondos insuficientes en la cuenta " + origen + ".");
            _saldos[origen] = saldoOrigen - monto;
            _saldos[destino] = checked(saldoDestino + monto);
            _registro.Registrar(EventoTransferencia, concepto, origen, destino, monto);
        }

        public long SumaDeSaldos()
        {
            long suma = 0L;
            for (int i = 0; i < _saldos.Count; i++) suma = checked(suma + _saldos[i]);
            return suma;
        }

        /// <summary>Lanza <see cref="InvarianteVioladaException"/> si se creó o destruyó dinero.</summary>
        public void VerificarConservacion()
        {
            long suma = SumaDeSaldos();
            if (suma != TotalEmitido)
                throw new InvarianteVioladaException(
                    "Conservación del dinero: los saldos suman " + suma + " pero se emitieron " + TotalEmitido + ".");
            for (int i = 0; i < _saldos.Count; i++)
                if (_saldos[i] < 0)
                    throw new InvarianteVioladaException("La cuenta " + i + " tiene saldo negativo.");
        }

        internal void AgregarA(ref Huella huella)
        {
            huella.Agregar(TotalEmitido);
            huella.Agregar((long)_saldos.Count);
            for (int i = 0; i < _saldos.Count; i++) huella.Agregar(_saldos[i]);
        }
    }

    /// <summary>Un invariante del motor dejó de cumplirse: la corrida no es confiable.</summary>
    public sealed class InvarianteVioladaException : Exception
    {
        public InvarianteVioladaException(string mensaje) : base(mensaje) { }
    }
}
