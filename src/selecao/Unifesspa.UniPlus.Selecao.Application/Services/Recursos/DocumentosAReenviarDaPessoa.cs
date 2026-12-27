namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Um documento que a pessoa anexa de novo, com a exigência e o grupo da pessoa da família que o envio registra.</summary>
/// <param name="Origens">Os itens de parecer que não aceitaram o documento, um por banca.</param>
public sealed record DocumentoRecusadoDaPessoa(
    DocumentoAReenviarNoRecurso Documento, DocumentoExigido Exigencia, string? GrupoCodigo, IReadOnlyList<OrigemDaRecusa> Origens);

/// <summary>O item do parecer publicado que não aceitou o documento e a banca que o emitiu: é ela que o reexamina.</summary>
public sealed record OrigemDaRecusa(Guid ItemDoParecerId, Guid BancaId);

/// <summary>
/// Os documentos que o parecer publicado da própria inscrição não aceitou. A tela do recurso e a conferência do envio leem daqui.
/// </summary>
/// <remarks>
/// A pessoa foi avaliada na versão do edital que a chamada segue, e é dela que saem a exigência, os formatos e o tamanho. O que
/// volta é dado pessoal sensível: quem chama só lê depois de conferir que a inscrição é da conta.
/// </remarks>
public sealed class DocumentosAReenviarDaPessoa(
    LeituraDaPessoaNasBancas leitura, ConfiguracaoVigenteDoProcesso configuracoes, IItensDoParecerPublicado itensDoParecer,
    IDocumentosDoRecurso doRecurso)
{
    // A conferência do envio e o registro do que foi reenviado leem a mesma lista no mesmo pedido: decifrar uma vez basta.
    private readonly Dictionary<(Guid AtoId, Guid InscricaoId), DocumentosRecusados> _lidos = [];

    internal async Task<DocumentosRecusados> ListarAsync(
        ResultadoRecorrivel resultado, Guid inscricaoId, CancellationToken cancellationToken)
    {
        if (!_lidos.TryGetValue((resultado.Ato.Id, inscricaoId), out DocumentosRecusados? lidos))
        {
            lidos = await LerAsync(resultado, inscricaoId, cancellationToken).ConfigureAwait(false);
            _lidos[(resultado.Ato.Id, inscricaoId)] = lidos;
        }

        return lidos;
    }

    private async Task<DocumentosRecusados> LerAsync(
        ResultadoRecorrivel resultado, Guid inscricaoId, CancellationToken cancellationToken)
    {
        IReadOnlyList<ParecerDeBanca> pareceres = await PareceresDaAnaliseAsync(resultado, inscricaoId, cancellationToken).ConfigureAwait(false);
        if (pareceres.Count == 0)
        {
            return DocumentosRecusados.Nenhum;
        }

        ConfiguracaoVigente versao = await VersaoDaChamadaAsync(resultado, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ItemDeBanca> itens = await ItensAsync(pareceres, cancellationToken).ConfigureAwait(false);

        IReadOnlyList<DocumentoRecusadoDaPessoa> recusados = Descrever(versao.Configuracao.Exigencias, itens);

        return new(versao, await DeQuemConstaAsync(recusados, inscricaoId, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>O nome do documento, na versão que rege o prazo ou, quando ela não o tem, na que a chamada segue.</summary>
    internal async Task<string> NomeDoDocumentoAsync(
        ResultadoRecorrivel resultado, Guid exigenciaId, CancellationToken cancellationToken) =>
        (await ExigenciaAsync(resultado, exigenciaId, cancellationToken).ConfigureAwait(false)).TipoDocumentoNome;

    /// <summary>A exigência, na versão que rege o prazo ou, quando ela não a tem, na que a chamada segue.</summary>
    internal async Task<DocumentoExigido> ExigenciaAsync(
        ResultadoRecorrivel resultado, Guid exigenciaId, CancellationToken cancellationToken)
    {
        DocumentoExigido? doPrazo = resultado.Envelope.Configuracao.Exigencias.DocumentosExigidos
            .SingleOrDefault(documento => documento.Id == exigenciaId);
        if (doPrazo is not null)
        {
            return doPrazo;
        }

        ConfiguracaoVigente versao = await VersaoDaChamadaAsync(resultado, cancellationToken).ConfigureAwait(false);

        return versao.Configuracao.Exigencias.DocumentosExigidos.Single(documento => documento.Id == exigenciaId);
    }

    private async Task<IReadOnlyList<ParecerDeBanca>> PareceresDaAnaliseAsync(
        ResultadoRecorrivel resultado, Guid inscricaoId, CancellationToken cancellationToken)
    {
        if (resultado.ChamadaId is null || LugarDaDecisaoDasBancas.Do(
                resultado.Envelope.Configuracao, resultado.Recurso, TipoMotivoDeDecisao.AnaliseDocumental) is not { } analise)
        {
            return [];
        }

        IReadOnlyList<ResultadoPublicadoDaAvaliacao> linhas = await leitura
            .LinhasDoAtoAsync(resultado.Ato, inscricaoId, cancellationToken).ConfigureAwait(false);

        return [.. linhas.Where(static linha => linha.Origem == OrigemDoResultadoDaAvaliacao.Parecer)
            .Select(static linha => linha.Avaliacao!)
            .Where(avaliacao => analise.Bancas.Contains(avaliacao.BancaId))
            .Select(static avaliacao => new ParecerDeBanca(avaliacao.ParecerId, avaliacao.BancaId))];
    }

    /// <summary>A versão do edital que a chamada do resultado segue: é nela que a pessoa foi avaliada.</summary>
    internal async Task<ConfiguracaoVigente> VersaoDaChamadaAsync(ResultadoRecorrivel resultado, CancellationToken cancellationToken)
    {
        ContextoDaPublicacao contexto = resultado.Ato.PublicacaoComContexto?.Contexto
            ?? throw new InvalidOperationException($"O ato {resultado.Ato.Id} não guarda a chamada que publica.");
        Result<ConfiguracaoVigente> versao = await configuracoes.LerDaVersaoAsync(
            resultado.Ato.ProcessoSeletivoId, contexto.VersaoDaConfiguracaoId, cancellationToken).ConfigureAwait(false);

        return versao.IsSuccess ? versao.Value! : throw ConfiguracaoVigenteDoProcesso.FalhaDeLeitura(versao.Error!);
    }

    private async Task<IReadOnlyList<ItemDeBanca>> ItensAsync(
        IReadOnlyList<ParecerDeBanca> pareceres, CancellationToken cancellationToken)
    {
        List<ItemDeBanca> itens = [];
        foreach ((Guid parecerId, Guid bancaId) in pareceres)
        {
            IReadOnlyList<ItemDoParecerPublicado> doParecer = await itensDoParecer.ListarAsync(parecerId, cancellationToken).ConfigureAwait(false);
            itens.AddRange(doParecer.Select(item => new ItemDeBanca(item, bancaId)));
        }

        return itens;
    }

    // O documento por pessoa só se grava para quem consta hoje na inscrição: a quem saiu dela o envio não se oferece nem se aceita.
    private async Task<IReadOnlyList<DocumentoRecusadoDaPessoa>> DeQuemConstaAsync(
        IReadOnlyList<DocumentoRecusadoDaPessoa> recusados, Guid inscricaoId, CancellationToken cancellationToken)
    {
        if (recusados.All(static recusado => recusado.GrupoCodigo is null))
        {
            return recusados;
        }

        IReadOnlySet<(string GrupoCodigo, string MembroId)> pessoas = await doRecurso
            .ListarPessoasAsync(inscricaoId, cancellationToken).ConfigureAwait(false);

        return
        [
            .. recusados.Where(recusado => recusado.GrupoCodigo is not { } grupo
                || pessoas.Contains((grupo, recusado.Documento.OcorrenciaId!))),
        ];
    }

    // Duas bancas que recusam o mesmo documento da mesma pessoa dão um só documento a reenviar, e as duas o reexaminam.
    internal static IReadOnlyList<DocumentoRecusadoDaPessoa> Descrever(
        ExigenciasDeclaradas declaradas, IReadOnlyList<ItemDeBanca> itens)
    {
        RegrasDeComprovacaoDaVersao regras = ExigenciasDoRecurso.RegrasDe(declaradas);
        Dictionary<Guid, DocumentoExigido> exigencias = declaradas.DocumentosExigidos.ToDictionary(static documento => documento.Id);
        Dictionary<Guid, Guid> bancaDoItem = itens.ToDictionary(static par => par.Item.Conteudo.ItemDoParecerId, static par => par.BancaId);

        return [.. DocumentosAReenviarNoRecurso.Listar(declaradas.DocumentosExigidos, [.. itens.Select(static par => par.Item)])
            .GroupBy(static documento => (documento.ExigenciaId, documento.OcorrenciaId))
            .Select(doDocumento => Recusado([.. doDocumento], exigencias, regras, bancaDoItem))];
    }

    private static DocumentoRecusadoDaPessoa Recusado(
        DocumentoAReenviarNoRecurso[] recusas, Dictionary<Guid, DocumentoExigido> exigencias, RegrasDeComprovacaoDaVersao regras,
        Dictionary<Guid, Guid> bancaDoItem) =>
        new(recusas[0], exigencias[recusas[0].ExigenciaId], GrupoDe(regras, recusas[0]),
            [.. recusas.Select(recusa => new OrigemDaRecusa(recusa.ItemDoParecerId, bancaDoItem[recusa.ItemDoParecerId]))]);

    private static string? GrupoDe(RegrasDeComprovacaoDaVersao regras, DocumentoAReenviarNoRecurso documento) =>
        documento.OcorrenciaId is null
            ? null
            : ExigenciaDaInscricao.Localizar(regras, documento.ExigenciaId)?.GrupoRepetido
                ?? throw new InvalidOperationException(
                    $"O parecer decide por pessoa a exigência {documento.ExigenciaId}, que não se repete por pessoa.");
}

internal sealed record ParecerDeBanca(Guid ParecerId, Guid BancaId);

internal sealed record ItemDeBanca(ItemDoParecerPublicado Item, Guid BancaId);

/// <param name="VersaoDaChamada">A versão em que a pessoa foi avaliada; nula quando não há documento recusado a ler.</param>
/// <param name="Documentos">Os documentos a reenviar, na ordem do parecer.</param>
internal sealed record DocumentosRecusados(ConfiguracaoVigente? VersaoDaChamada, IReadOnlyList<DocumentoRecusadoDaPessoa> Documentos)
{
    internal static DocumentosRecusados Nenhum { get; } = new(null, []);
}
