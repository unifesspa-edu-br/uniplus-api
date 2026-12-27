namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using System.ComponentModel;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

/// <summary>
/// O parecer sobre todos os documentos do cadastro, em um só envio. O resultado do parecer não é informado: é calculado das decisões e
/// das exigências do edital.
/// </summary>
/// <param name="Itens">A decisão sobre cada documento do cadastro.</param>
/// <param name="Marcacoes">A resposta a cada item da lista de conferência da banca.</param>
/// <param name="MotivoFavoravelId">
/// O motivo do aceite: obrigatório quando todas as exigências que contam para o resultado são atendidas, mesmo com documento não aceito, e
/// nulo quando alguma não é.
/// </param>
/// <param name="TextoDoAceite">
/// A justificativa do aceite, de até 2.000 caracteres: obrigatória e nula nos mesmos casos do motivo. É guardada cifrada.
/// </param>
/// <param name="VersaoDasMarcacoes">
/// A versão das marcações salvas que foi lida ao abrir o cadastro; ausente quando não havia marcação salva.
/// </param>
public sealed record RegistrarParecerDaBancaRequest(
    [property: ObrigatorioNoContrato, Description("Obrigatório; envie todos os documentos do cadastro.")]
    IReadOnlyList<DecisaoDoDocumentoRequest>? Itens,
    [property: ObrigatorioNoContrato, Description("Obrigatório; envie [] quando a banca não tem lista de conferência.")]
    IReadOnlyList<MarcacaoDaConferenciaRequest>? Marcacoes,
    Guid? MotivoFavoravelId = null,
    string? TextoDoAceite = null,
    string? VersaoDasMarcacoes = null)
{
    // O parecer é dado protegido: a impressão padrão do registro o levaria aos logs.
    public override string ToString() => nameof(RegistrarParecerDaBancaRequest);

    // A lista ausente e o elemento nulo seguem vazios, para que o domínio os recuse junto das demais causas.
    internal ParecerInformado ParaParecer() => new(
        MotivoFavoravelId,
        TextoDoAceite,
        [.. (Itens ?? []).Select(static item => Decisao(item))],
        [.. (Marcacoes ?? []).Select(static marcacao => Marcacao(marcacao))]);

    internal static DecisaoInformada Decisao(DecisaoDoDocumentoRequest? item) =>
        new(item?.ItemId, item?.Resultado, item?.MotivoId, item?.Texto, item?.ItensDoEdital, item?.DataDeEmissao, item?.DataDeVencimento);

    private static MarcacaoInformada Marcacao(MarcacaoDaConferenciaRequest? marcacao) => new(marcacao?.Chave, marcacao?.Resposta);
}

/// <summary>A decisão sobre um documento do cadastro.</summary>
/// <param name="ItemId">O documento, pelo identificador que a consulta do cadastro devolve.</param>
/// <param name="Resultado">Se o documento atende à exigência.</param>
/// <param name="MotivoId">O motivo de não aceitar: obrigatório no documento não aceito, e nulo no aceito.</param>
/// <param name="Texto">A explicação de não aceitar, de até 2.000 caracteres: obrigatória no documento não aceito, e nula no aceito.</param>
/// <param name="ItensDoEdital">
/// Os itens do edital que o documento não aceito descumpre: cada um com 1 a 20 caracteres, numa só linha, sem repetir.
/// </param>
/// <param name="DataDeEmissao">
/// A data em que o documento foi emitido; com vários arquivos, a mais antiga. Obrigatória no documento aceito quando o edital dá prazo de
/// emissão, opcional no não aceito, e recusada quando o edital não dá esse prazo.
/// </param>
/// <param name="DataDeVencimento">
/// A data em que o documento vence; com vários arquivos, a mais próxima. Obrigatória no documento aceito quando o edital exige documento
/// dentro da validade, opcional no não aceito, e recusada quando o edital não exige.
/// </param>
public sealed record DecisaoDoDocumentoRequest(
    [property: ObrigatorioNoContrato] Guid? ItemId,
    [property: ObrigatorioNoContrato, AceitaCodigosDe<ResultadoDoItemDoParecer>] string? Resultado,
    Guid? MotivoId = null,
    string? Texto = null,
    IReadOnlyList<string>? ItensDoEdital = null,
    DateOnly? DataDeEmissao = null,
    DateOnly? DataDeVencimento = null)
{
    public override string ToString() => nameof(DecisaoDoDocumentoRequest);
}

/// <summary>A resposta a um item da lista de conferência da banca.</summary>
/// <param name="Chave">O item de conferência, pela chave que a consulta do cadastro devolve.</param>
/// <param name="Resposta">A resposta, que orienta a análise e não muda o resultado do parecer.</param>
public sealed record MarcacaoDaConferenciaRequest(
    [property: ObrigatorioNoContrato] string? Chave,
    [property: ObrigatorioNoContrato, AceitaCodigosDe<RespostaDaConferencia>] string? Resposta)
{
    public override string ToString() => nameof(MarcacaoDaConferenciaRequest);
}
