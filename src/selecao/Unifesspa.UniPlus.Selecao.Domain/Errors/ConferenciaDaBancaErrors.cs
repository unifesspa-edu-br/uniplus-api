namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>As recusas das respostas à lista de conferência, com o texto que quem avalia lê.</summary>
public static class ConferenciaDaBancaErrors
{
    public static DomainError ItemDeConferenciaNaoInformado() => new(CodigosDeValidacao.Obrigatorio, "Informe de qual item de conferência é a resposta.");

    public static DomainError NenhumaMarcacaoInformada() => new(CodigosDeValidacao.Obrigatorio, "Informe ao menos uma alteração.");

    public static DomainError SomenteNaPreAnalise() => new(ConferenciaDaBancaErrorCodes.SomenteNaPreAnalise,
        "Só a pré-análise pede reenvio e registra parecer preliminar.");
    public static DomainError RespostaNaoInformada() => new(CodigosDeValidacao.Obrigatorio, "Informe a resposta do item de conferência.");

    public static DomainError MarcacaoNaoSeAplica() => new(ConferenciaDaBancaErrorCodes.MarcacaoNaoSeAplica, "Retire a marcação deste item.");

    public static DomainError MarcacaoRepetida() => new(ConferenciaDaBancaErrorCodes.MarcacaoRepetida, "Informe uma só resposta para cada item.");

    public static DomainError RespostaInvalida() => new(ConferenciaDaBancaErrorCodes.RespostaInvalida, "Informe ATENDIDO, NAO_ATENDIDO ou NAO_SE_APLICA.");

    public static DomainError ItemSemMarcacao() => new(ConferenciaDaBancaErrorCodes.ItemSemMarcacao, "Responda a todos os itens de conferência.");

    public static DomainError ListaAcimaDoLimite() => new(ConferenciaDaBancaErrorCodes.ListaAcimaDoLimite,
        "A lista de conferência desta banca tem itens demais para registrar o parecer. Avise a presidência.");

    public static DomainError AlteradaEmOutraAba() => new(ConferenciaDaBancaErrorCodes.AlteradaEmOutraAba,
        "As marcações salvas mudaram depois que você abriu o cadastro. Abra o cadastro de novo antes de registrar.");
}
