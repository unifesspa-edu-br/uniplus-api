namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>O parecer como quem avalia o enviou, antes de qualquer conferência.</summary>
/// <param name="MotivoFavoravelId">O motivo do aceite, um só para o parecer inteiro.</param>
/// <param name="TextoDoAceite">A justificativa do aceite, uma só para o parecer inteiro.</param>
/// <param name="Itens">As decisões por documento.</param>
/// <param name="Marcacoes">As respostas da lista de conferência.</param>
public sealed record ParecerInformado(
    Guid? MotivoFavoravelId, string? TextoDoAceite, IReadOnlyList<DecisaoInformada> Itens, IReadOnlyList<MarcacaoInformada> Marcacoes)
{
    // O texto e a resposta do parecer não vão para log nem para mensagem de erro.
    public override string ToString() => nameof(ParecerInformado);
}

/// <summary>A decisão sobre um documento como foi enviada.</summary>
public sealed record DecisaoInformada(Guid? ItemId, string? Resultado, Guid? MotivoId, string? Texto, IReadOnlyList<string?>? ItensDoEdital)
{
    /// <summary>O resultado, ou nulo quando o código enviado falta ou não existe.</summary>
    internal ResultadoDoItemDoParecer? ResultadoReconhecido =>
        CatalogoDe<ResultadoDoItemDoParecer>.TentarObter(Resultado, out ResultadoDoItemDoParecer valor) ? valor : null;

    public override string ToString() => nameof(DecisaoInformada);
}

/// <summary>A resposta a um item de conferência como foi enviada.</summary>
public sealed record MarcacaoInformada(string? Chave, string? Resposta)
{
    /// <summary>A resposta, ou nulo quando o código enviado falta ou não existe.</summary>
    internal RespostaDaConferencia? RespostaReconhecida =>
        CatalogoDe<RespostaDaConferencia>.TentarObter(Resposta, out RespostaDaConferencia valor) ? valor : null;

    public override string ToString() => nameof(MarcacaoInformada);
}
