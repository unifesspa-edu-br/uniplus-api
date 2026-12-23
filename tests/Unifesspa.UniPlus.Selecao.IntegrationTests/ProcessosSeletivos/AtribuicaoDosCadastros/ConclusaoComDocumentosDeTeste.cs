namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using System.Text.Json;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ApuracaoDaHomologacao;

/// <summary>Os comprovantes que o registro de um documento pode apontar; só o conferido é aceito.</summary>
internal sealed record ComprovantesDaPreAnalise(Guid Conferido, Guid NaoConferido, Guid DeOutraInscricao, Guid Inexistente);

/// <summary>
/// Um cadastro fictício com a pré-análise concluída sobre dois documentos, um da pessoa candidata e outro de alguém da família.
/// A conclusão é gravada pelo domínio, sem a cifra.
/// </summary>
internal sealed class ConclusaoComDocumentosDeTeste
{
    internal const string Membro = "membro-1";

    private static readonly DateTimeOffset Instante = CenarioDeDesignacaoParaAutorizacao.Inicio.AddDays(1);
    private readonly Guid _daPessoa = Guid.CreateVersion7();
    private readonly Guid _daFamilia = Guid.CreateVersion7();
    private readonly CenarioDeDesignacaoParaAutorizacao _designacoes;
    private readonly AvaliacaoDaConvocacao _avaliacao;

    private ConclusaoComDocumentosDeTeste(
        CenarioDeDesignacaoParaAutorizacao designacoes, AvaliacaoDaConvocacao avaliacao, ComprovantesDaPreAnalise comprovantes)
    {
        _designacoes = designacoes;
        _avaliacao = avaliacao;
        Comprovantes = comprovantes;
    }

    internal ComprovantesDaPreAnalise Comprovantes { get; }

    internal ConclusaoDaPreAnalise Primeira { get; private set; } = null!;

    internal static async Task<ConclusaoComDocumentosDeTeste> IncluirAsync(CenarioDeDesignacaoParaAutorizacao designacoes)
    {
        AvaliacaoDaConvocacao avaliacao = await EncaminhamentosDeTeste.GravarUmAsync(designacoes);
        ComprovantesDaPreAnalise comprovantes = await IncluirComprovantesAsync(designacoes, avaliacao);
        designacoes.Contexto.Add(avaliacao.Assumir(designacoes.Presidencia, Instante).Value!);
        await designacoes.Contexto.SaveChangesAsync();
        ConclusaoComDocumentosDeTeste caso = new(designacoes, avaliacao, comprovantes);
        caso.Primeira = await caso.ConcluirEGravarAsync(ultima: null);
        return caso;
    }

    // Os três últimos entram nos conferidos para que cada recusa do documento venha só da condição que o teste quer provar.
    internal async Task<ConclusaoDaPreAnalise> ConcluirEGravarAsync(ConclusaoDaPreAnalise? ultima)
    {
        ConclusaoCifrada cifrada = new(Guid.CreateVersion7(), ConteudoCifradoDasMarcacoes.Reidratar([1]), null, [],
            [Documento(_daPessoa, null), Documento(_daFamilia, Membro)]);
        ConclusaoDaPreAnalise conclusao = _avaliacao.ConcluirPreAnalise(_designacoes.Presidencia, cifrada,
            [Comprovantes.Conferido, Comprovantes.DeOutraInscricao, Comprovantes.Inexistente], ultima, Instante).Value!;
        _designacoes.Contexto.Add(conclusao);
        await _designacoes.Contexto.SaveChangesAsync();
        return conclusao;
    }

    internal async Task ReabrirAsync(ConclusaoDaPreAnalise ultima)
    {
        _designacoes.Contexto.Add(_avaliacao.Reabrir(_designacoes.Presidencia, ultima, Instante).Value!);
        await _designacoes.Contexto.SaveChangesAsync();
    }

    internal Task<Guid> DocumentoDaPrimeiraAsync(string? ocorrencia) => _designacoes.Contexto.DocumentosDaPreAnalise.AsNoTracking()
        .Where(documento => documento.ConclusaoId == Primeira.Id && documento.OcorrenciaId == ocorrencia)
        .Select(static documento => documento.Id)
        .SingleAsync();

    /// <summary>Tudo o que está gravado de cada documento da conclusão, para comparar antes e depois.</summary>
    internal async Task<IReadOnlyList<string>> DocumentosAsync(Guid conclusaoId) =>
    [
        .. (await _designacoes.Contexto.DocumentosDaPreAnalise.AsNoTracking()
            .Where(documento => documento.ConclusaoId == conclusaoId).OrderBy(static documento => documento.Id).ToListAsync())
            .Select(Retrato),
    ];

    private static string Retrato(DocumentoDaPreAnalise documento) => JsonSerializer.Serialize(new
    {
        documento.Id,
        documento.ConclusaoId,
        documento.ExigenciaId,
        documento.OcorrenciaId,
        documento.ComprovanteId,
        Conteudo = documento.Conteudo.ParaBytes(),
    });

    private DocumentoCifradoDaPreAnalise Documento(Guid exigencia, string? ocorrencia) =>
        new(Guid.CreateVersion7(), exigencia, ocorrencia, Comprovantes.Conferido, ConteudoCifradoDoParecer.Reidratar([1]));

    private static async Task<ComprovantesDaPreAnalise> IncluirComprovantesAsync(
        CenarioDeDesignacaoParaAutorizacao designacoes, AvaliacaoDaConvocacao avaliacao)
    {
        Guid inscricao = designacoes.Contexto.EncaminhamentosDaConvocacao.Local.Single(e => e.Id == avaliacao.EncaminhamentoId).InscricaoId;
        Guid outra = (await EncaminhamentosDeTeste.ConvocarAsync(designacoes)).InscricaoId;
        await ComprovanteDeTeste.InserirAsync(designacoes.Contexto, [inscricao, inscricao, outra]);
        Guid[] daInscricao = await ComprovantesDaInscricaoAsync(designacoes, inscricao);
        Guid daOutra = (await ComprovantesDaInscricaoAsync(designacoes, outra)).Single();
        return new(daInscricao[0], daInscricao[1], daOutra, Guid.CreateVersion7());
    }

    private static Task<Guid[]> ComprovantesDaInscricaoAsync(CenarioDeDesignacaoParaAutorizacao designacoes, Guid inscricao) =>
        designacoes.Contexto.Database
            .SqlQuery<Guid>($"SELECT id AS \"Value\" FROM selecao.comprovantes_inscricao WHERE inscricao_id = {inscricao}")
            .ToArrayAsync();
}
