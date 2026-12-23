namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Códigos de erro das respostas à lista de conferência da banca.</summary>
public static class ConferenciaDaBancaErrorCodes
{
    public const string MarcacaoNaoSeAplica = "ConferenciaDaBanca.MarcacaoNaoSeAplica";
    public const string SomenteNaPreAnalise = "ConferenciaDaBanca.SomenteNaPreAnalise";

    public const string MarcacaoRepetida = "ConferenciaDaBanca.MarcacaoRepetida";
    public const string RespostaInvalida = "ConferenciaDaBanca.RespostaInvalida";
    public const string ItemSemMarcacao = "ConferenciaDaBanca.ItemSemMarcacao";
    public const string ListaAcimaDoLimite = "ConferenciaDaBanca.ListaAcimaDoLimite";

    /// <summary>As marcações salvas mudaram depois da leitura que o pedido informa.</summary>
    public const string AlteradaEmOutraAba = "ConferenciaDaBanca.AlteradaEmOutraAba";
}
