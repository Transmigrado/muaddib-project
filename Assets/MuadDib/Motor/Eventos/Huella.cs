namespace MuadDib.Motor.Eventos
{
    /// <summary>
    /// Huella FNV-1a de 64 bits, acumulativa. Sirve para comparar dos corridas (o dos
    /// estados) con un solo número. No es criptográfica.
    /// </summary>
    public struct Huella
    {
        private const ulong Base = 14695981039346656037UL;
        private const ulong Primo = 1099511628211UL;

        private ulong _valor;
        private bool _iniciada;

        public ulong Valor => _iniciada ? _valor : Base;

        public void Agregar(long dato)
        {
            unchecked
            {
                ulong h = Valor;
                ulong d = (ulong)dato;
                for (int i = 0; i < 8; i++)
                {
                    h ^= d & 0xFF;
                    h *= Primo;
                    d >>= 8;
                }
                _valor = h;
                _iniciada = true;
            }
        }

        public void Agregar(string texto)
        {
            unchecked
            {
                ulong h = Valor;
                int largo = texto == null ? 0 : texto.Length;
                for (int i = 0; i < largo; i++)
                {
                    h ^= texto[i];
                    h *= Primo;
                }
                _valor = h;
                _iniciada = true;
            }
            // El largo separa textos consecutivos ("ab","c" ≠ "a","bc").
            Agregar((long)(texto == null ? -1 : texto.Length));
        }
    }
}
