namespace MisFinanzas.Modelos
{
    // Comentario: Una moneda de la cartera fría con su último precio conocido.
    public class MonedaCripto
    {
        public int iId { get; set; }
        public string strNombre { get; set; } = "";
        public string strSimbolo { get; set; } = "";
        public string strIdApi { get; set; } = "";
        public decimal decCantidad { get; set; }
        public decimal? decPrecio { get; set; }
        public decimal? decCambio24h { get; set; }
        public DateTime? dtPrecio { get; set; }
        public decimal decValor => decCantidad * (decPrecio ?? 0);
    }
}
