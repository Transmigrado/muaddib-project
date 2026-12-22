using System;

namespace MuadDib.Motor.Azar
{
    /// <summary>
    /// Generador PCG32 (variante XSH-RR 64/32 de M. O'Neill). Es el único origen de
    /// azar permitido en el motor: nunca UnityEngine.Random ni System.Random.
    ///
    /// Es un struct mutable: hay que guardarlo en una variable local y pasarlo por
    /// <c>ref</c>. Una copia repite la misma secuencia que el original.
    /// </summary>
    public struct Pcg32
    {
        private const ulong Multiplicador = 6364136223846793005UL;

        private ulong _estado;
        private readonly ulong _incremento;

        /// <param name="semilla">Estado inicial.</param>
        /// <param name="flujo">Selecciona una de las 2^63 secuencias independientes.</param>
        public Pcg32(ulong semilla, ulong flujo)
        {
            _estado = 0UL;
            _incremento = (flujo << 1) | 1UL;
            SiguienteUInt32();
            unchecked { _estado += semilla; }
            SiguienteUInt32();
        }

        /// <summary>Siguiente entero uniforme de 32 bits.</summary>
        public uint SiguienteUInt32()
        {
            unchecked
            {
                ulong anterior = _estado;
                _estado = anterior * Multiplicador + _incremento;
                uint mezclado = (uint)(((anterior >> 18) ^ anterior) >> 27);
                int rotacion = (int)(anterior >> 59);
                return (mezclado >> rotacion) | (mezclado << ((-rotacion) & 31));
            }
        }

        /// <summary>Siguiente entero uniforme de 64 bits (dos extracciones).</summary>
        public ulong SiguienteUInt64()
        {
            ulong alto = SiguienteUInt32();
            ulong bajo = SiguienteUInt32();
            return (alto << 32) | bajo;
        }

        /// <summary>Entero uniforme en [0, limite), sin sesgo de módulo.</summary>
        public uint Acotado(uint limite)
        {
            if (limite == 0) throw new ArgumentOutOfRangeException(nameof(limite), "El límite debe ser positivo.");
            uint umbral = unchecked(0u - limite) % limite;
            while (true)
            {
                uint r = SiguienteUInt32();
                if (r >= umbral) return r % limite;
            }
        }

        /// <summary>Entero uniforme en [0, limiteExclusivo).</summary>
        public int Entero(int limiteExclusivo)
        {
            if (limiteExclusivo <= 0) throw new ArgumentOutOfRangeException(nameof(limiteExclusivo), "El límite debe ser positivo.");
            return (int)Acotado((uint)limiteExclusivo);
        }

        /// <summary>Entero uniforme en [minimo, maximo], ambos incluidos.</summary>
        public long Rango(long minimo, long maximo)
        {
            if (maximo < minimo) throw new ArgumentException("El máximo no puede ser menor que el mínimo.");
            ulong amplitud = unchecked((ulong)(maximo - minimo)) + 1UL; // 0 = todo el rango de 64 bits
            if (amplitud == 0UL) return unchecked((long)SiguienteUInt64());
            ulong umbral = unchecked(0UL - amplitud) % amplitud;
            while (true)
            {
                ulong r = SiguienteUInt64();
                if (r >= umbral) return unchecked(minimo + (long)(r % amplitud));
            }
        }

        /// <summary>
        /// Verdadero con probabilidad numerador/denominador. Las probabilidades se
        /// expresan como fracción de enteros para no depender de punto flotante.
        /// </summary>
        public bool Ocurre(uint numerador, uint denominador)
        {
            if (denominador == 0) throw new ArgumentOutOfRangeException(nameof(denominador), "El denominador debe ser positivo.");
            if (numerador > denominador) throw new ArgumentOutOfRangeException(nameof(numerador), "La probabilidad no puede superar 1.");
            return Acotado(denominador) < numerador;
        }
    }
}
