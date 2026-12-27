namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

/// <summary>Um documento que a decisão contestada avaliou.</summary>
/// <param name="ExigenciaId">A exigência de documento.</param>
/// <param name="Atual">O documento como está no cadastro; nulo quando ele já não consta.</param>
/// <param name="Decisao">A decisão sobre o documento; nula quando a banca decidiu o cadastro por votação.</param>
/// <param name="Mudou">Se a pessoa trocou o documento depois da decisão.</param>
/// <param name="Arquivos">Os arquivos que a decisão viu e que a banca do recurso pode abrir.</param>
internal sealed record DocumentoContestado(Guid ExigenciaId, DocumentoDoCadastro? Atual, ConteudoDoItemDoParecer? Decisao, bool Mudou,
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
            ? DoParecer(parecer, decisoes, cadastro, evidencia)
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

    private static DocumentoContestado[] DoParecer(
        ParecerDaBanca parecer, DecisoesDoParecer decisoes, ItensDoCadastro cadastro, EvidenciaDaDecisao evidencia)
    {
        Dictionary<Guid, ConteudoDoItemDoParecer> porItem = decisoes.Documentos.ToDictionary(static decisao => decisao.ItemDoParecerId);
        List<DocumentoDoCadastro> atuais = [.. cadastro.Lido.Documentos];

        return [.. parecer.Itens.Select(item => Confrontado(item, porItem[item.Id], atuais, evidencia))
            .OrderBy(documento => documento.Atual is { } atual ? atuais.IndexOf(atual) : atuais.Count)
            .ThenBy(static documento => documento.ExigenciaId)];
    }

    // O item guarda a prova dos arquivos analisados: reenviar o formulário com os mesmos arquivos não é trocar o documento.
    private static DocumentoContestado Confrontado(
        ItemDoParecer item, ConteudoDoItemDoParecer decisao, List<DocumentoDoCadastro> atuais, EvidenciaDaDecisao evidencia)
    {
        DocumentoDoCadastro? atual = atuais.SingleOrDefault(documento =>
            documento.Exigencia.Id == item.ExigenciaId && documento.OcorrenciaId == item.OcorrenciaId);
        string[] doEnvio = evidencia.DoEnvio(item.ComprovanteId, item.ExigenciaId, item.OcorrenciaId);

        return new(item.ExigenciaId, atual, decisao, Impressao(atual) != decisao.Arquivos,
            Avaliados(atual, decisao.Arquivos, doEnvio, evidencia));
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
        string[] doEnvio = evidencia.DoMaisRecente(conferidos, documento.Exigencia.Id, documento.OcorrenciaId);
        ArquivosAnalisados avaliados = ArquivosAnalisados.De(doEnvio);

        return new(documento.Exigencia.Id, documento, Decisao: null, Impressao(documento) != avaliados,
            Avaliados(documento, avaliados, doEnvio, evidencia));
    }

    private static ArquivosAnalisados Impressao(DocumentoDoCadastro? documento) =>
        ArquivosAnalisados.De([.. (documento?.Arquivos ?? []).Select(static arquivo => arquivo.HashSha256)]);

    private static IReadOnlyList<ArquivoDoCadastro> Avaliados(DocumentoDoCadastro? atual, ArquivosAnalisados avaliados,
        string[] doEnvio, EvidenciaDaDecisao evidencia)
    {
        if (atual is not { AcessoPermitido: true }) { return []; }
        if (Impressao(atual) == avaliados) { return atual.Arquivos; }

        return ArquivosAnalisados.De(doEnvio) == avaliados
            ? Recuperados(doEnvio, [.. atual.Arquivos, .. evidencia.Retirados(atual)])
            : [];
    }

    // Ou o conjunto inteiro que a decisão viu, ou nenhum: parte dele passaria pelo todo.
    private static List<ArquivoDoCadastro> Recuperados(string[] doEnvio, List<ArquivoDoCadastro> guardados)
    {
        List<ArquivoDoCadastro> recuperados = [];
        foreach (string resumo in doEnvio)
        {
            int posicao = guardados.FindIndex(arquivo => arquivo.HashSha256 == resumo);
            if (posicao < 0) { return []; }

            recuperados.Add(guardados[posicao] with { Rotulo = $"Arquivo {recuperados.Count + 1}" });
            guardados.RemoveAt(posicao);
        }

        return recuperados;
    }
}
