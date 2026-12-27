namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

/// <summary>Um documento que a decisão contestada avaliou.</summary>
/// <param name="ExigenciaId">A exigência de documento.</param>
/// <param name="Atual">O documento como está no cadastro; nulo quando ele já não consta.</param>
/// <param name="Decisao">A decisão sobre o documento; nula quando a banca decidiu o cadastro por votação.</param>
/// <param name="Arquivos">Os arquivos que a decisão viu e que a banca do recurso pode abrir.</param>
internal sealed record DocumentoContestado(Guid ExigenciaId, DocumentoDoCadastro? Atual, ConteudoDoItemDoParecer? Decisao,
    IReadOnlyList<ArquivoDoCadastro> Arquivos)
{
    // A impressão padrão do registro levaria o texto do parecer aos logs.
    public override string ToString() => nameof(DocumentoContestado);
}

/// <summary>Os documentos que o parecer publicado avaliou, confrontados com os que o cadastro tem hoje, na ordem do edital.</summary>
internal static class DocumentosDaDecisaoContestada
{
    /// <summary>
    /// No ato individual, são os documentos que o parecer decidiu; na votação, que não decide documento a documento, os que cabem à
    /// banca.
    /// </summary>
    internal static IReadOnlyList<DocumentoContestado> De(
        ParecerDaBanca parecer, DecisoesDoParecer decisoes, ItensDoCadastro cadastro, EvidenciaDaDecisao evidencia) =>
        parecer.Itens.Count > 0
            ? DoParecer(parecer, decisoes, cadastro)
            : DaVotacao(parecer, cadastro, evidencia);

    /// <summary>As decisões como quem julga o recurso as pode ver, pela mesma regra do parecer aberto no cadastro.</summary>
    internal static DecisoesDoParecer ParaQuemLe(DecisoesDoParecer decisoes, ParecerDaBanca parecer, ItensDoCadastro cadastro)
    {
        DocumentosQueQuemLeAbre leitura = new(cadastro.ItensAbriveis());
        Dictionary<Guid, Guid> noCadastro = parecer.Itens.ToDictionary(static item => item.Id,
            item => ItemDaAnalise.IdentificadorDe(cadastro.AvaliacaoId, item.ExigenciaId, item.OcorrenciaId));

        return new(decisoes.Conteudo with { Texto = leitura.TextoSobreOConjunto(decisoes.Conteudo.Texto, noCadastro.Values) },
            [.. decisoes.Documentos.Select(documento => leitura.Abre(noCadastro[documento.ItemDoParecerId])
                ? documento
                : documento with { MotivoId = null, Texto = null, ItensDoEdital = [] })]);
    }

    private static DocumentoContestado[] DoParecer(ParecerDaBanca parecer, DecisoesDoParecer decisoes, ItensDoCadastro cadastro)
    {
        Dictionary<Guid, ConteudoDoItemDoParecer> porItem = decisoes.Documentos.ToDictionary(static decisao => decisao.ItemDoParecerId);
        List<DocumentoDoCadastro> atuais = [.. cadastro.Lido.Documentos];

        return [.. parecer.Itens.Select(item => Confrontado(item, porItem[item.Id], atuais))
            .OrderBy(documento => documento.Atual is { } atual ? atuais.IndexOf(atual) : atuais.Count)
            .ThenBy(static documento => documento.ExigenciaId)];
    }

    // O item guarda a prova dos arquivos analisados.
    private static DocumentoContestado Confrontado(ItemDoParecer item, ConteudoDoItemDoParecer decisao, List<DocumentoDoCadastro> atuais)
    {
        DocumentoDoCadastro? atual = atuais.SingleOrDefault(documento =>
            documento.Exigencia.Id == item.ExigenciaId && documento.OcorrenciaId == item.OcorrenciaId);

        return new(item.ExigenciaId, atual, decisao, Avaliados(atual, decisao.Arquivos));
    }

    private static DocumentoContestado[] DaVotacao(ParecerDaBanca parecer, ItensDoCadastro cadastro, EvidenciaDaDecisao evidencia)
    {
        HashSet<Guid> daBanca = [.. cadastro.Analise.ADecidir.Select(static item => item.ItemId)];

        return [.. cadastro.Lido.Documentos.Where(documento => daBanca.Contains(cadastro.ItemDe(documento)))
            .Select(documento => NaVotacao(documento, parecer.ComprovantesConferidos, evidencia))];
    }

    // Sem prova por documento, a votação viu o que registraram os comprovantes que ela conferiu.
    private static DocumentoContestado NaVotacao(
        DocumentoDoCadastro documento, IReadOnlyList<Guid> conferidos, EvidenciaDaDecisao evidencia)
    {
        ArquivosAnalisados avaliados = ArquivosAnalisados.De(
            evidencia.DoMaisRecente(conferidos, documento.Exigencia.Id, documento.OcorrenciaId));

        return new(documento.Exigencia.Id, documento, Decisao: null, Avaliados(documento, avaliados));
    }

    // Os arquivos do cadastro só saem quando são os que a decisão viu: outro arquivo nunca passa por avaliado.
    private static IReadOnlyList<ArquivoDoCadastro> Avaliados(DocumentoDoCadastro? atual, ArquivosAnalisados avaliados) =>
        atual is { AcessoPermitido: true }
            && ArquivosAnalisados.De([.. atual.Arquivos.Select(static arquivo => arquivo.HashSha256)]) == avaliados
            ? atual.Arquivos
            : [];
}
