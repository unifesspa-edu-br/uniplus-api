namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Domain.Entities;
using Domain.Enums;
using Domain.Interfaces;
using Domain.ValueObjects;

using DTOs;

using Kernel.Results;

using Services.Inscricoes;

/// <summary>
/// Os arquivos que o candidato enviou, lidos do banco uma vez, e as visões que o fluxo da inscrição precisa deles: o
/// que atende as exigências, o que o comprovante registra, o que a tela mostra e o que ainda espera o resultado.
/// </summary>
public sealed class ArquivosDaInscricao
{
    private readonly IReadOnlyDictionary<Guid, IDocumentoDaInscricao> _apresentacoes;
    private readonly HashSet<Guid> _retirados;
    private readonly Dictionary<Guid, Guid> _preenchimentosDasCorrecoes;
    private readonly IReadOnlyDictionary<Guid, string> _formularios;
    private readonly PermissaoParaAlterarArquivos? _permissao;

    public PermissaoParaAlterarArquivos Permissao => _permissao ?? throw new InvalidOperationException("A permissão para alterar arquivos não foi carregada.");

    private ArquivosDaInscricao(IReadOnlyDictionary<Guid, IDocumentoDaInscricao> apresentacoes, IReadOnlyList<ArquivoDaApresentacao> arquivos, CorrecoesDaInscricao? correcoes, IReadOnlyDictionary<Guid, string> formularios, PermissaoParaAlterarArquivos? permissao)
    {
        _apresentacoes = apresentacoes;
        IReadOnlyCollection<CorrecaoPendente> todas = correcoes?.Todas ?? [];
        _preenchimentosDasCorrecoes = todas.ToDictionary(static correcao => correcao.Id, static correcao => correcao.PreenchimentoId);
        _retirados = [.. todas.SelectMany(static correcao => correcao.ArquivosRetirados)];
        _formularios = formularios;
        _permissao = permissao;
        Arquivos = arquivos;
    }

    private ArquivosDaInscricao(ArquivosDaInscricao origem, IReadOnlyList<ArquivoDaApresentacao> arquivos)
    {
        _apresentacoes = origem._apresentacoes;
        _retirados = origem._retirados;
        _preenchimentosDasCorrecoes = origem._preenchimentosDasCorrecoes;
        _formularios = origem._formularios;
        _permissao = origem._permissao;
        Arquivos = arquivos;
    }

    /// <summary>Os arquivos que têm apresentação, em qualquer situação, sem rastreamento.</summary>
    public IReadOnlyList<ArquivoDaApresentacao> Arquivos { get; }

    internal static ArquivosDaInscricao Criar(
        IReadOnlyDictionary<Guid, IDocumentoDaInscricao> apresentacoes, IReadOnlyList<ArquivoDaApresentacao> arquivos, CorrecoesDaInscricao? correcoes, IReadOnlyDictionary<Guid, string> formularios, PermissaoParaAlterarArquivos? permissao) =>
        new(apresentacoes, arquivos, correcoes, formularios, permissao);

    public ArquivosDaInscricao DosEnviados() =>
        new(this, [.. Arquivos.Where(static arquivo => arquivo.ApresentacaoId.HasValue)]);

    public IDocumentoDaInscricao ApresentacaoDe(ArquivoDaApresentacao arquivo)
    {
        ArgumentNullException.ThrowIfNull(arquivo);
        return _apresentacoes[(arquivo.ApresentacaoId ?? arquivo.ApresentacaoDaCorrecaoPendenteId)!.Value];
    }

    public string? FormularioDe(ArquivoDaApresentacao arquivo)
    {
        ArgumentNullException.ThrowIfNull(arquivo);
        Guid? apresentacaoId = arquivo.ApresentacaoId ?? arquivo.ApresentacaoDaCorrecaoPendenteId;
        if (apresentacaoId is not { } id || !_apresentacoes.TryGetValue(id, out IDocumentoDaInscricao? apresentacao)) return null;
        Guid? preenchimento = apresentacao is ApresentacaoDeDocumento documento ? documento.PreenchimentoId
            : _preenchimentosDasCorrecoes.TryGetValue(((ApresentacaoDaCorrecaoPendente)apresentacao).CorrecaoPendenteId, out Guid encontrado) ? encontrado : null;
        return preenchimento is { } preenchimentoId ? _formularios.GetValueOrDefault(preenchimentoId) : null;
    }

    public DomainError? RecusaDaAlteracao(ArquivoDaApresentacao arquivo) => FormularioDe(arquivo) is { } codigo
        ? Permissao.RecusaDaAlteracao(codigo) : AcessoAoDocumentoDaInscricao.ArquivoNaoEncontrado;

    public DomainError? RecusaDoPrazoDe(ArquivoDaApresentacao arquivo) => FormularioDe(arquivo) is { } codigo
        ? Permissao.RecusaDoPrazo(codigo) : AcessoAoDocumentoDaInscricao.ArquivoNaoEncontrado;

    public bool PodeRemover(ArquivoDaApresentacao arquivo)
    {
        ArgumentNullException.ThrowIfNull(arquivo);
        return !JaSaiuDaInscricao(arquivo) && RecusaDaAlteracao(arquivo) is null;
    }

    public bool JaSaiuDaInscricao(ArquivoDaApresentacao arquivo)
    {
        ArgumentNullException.ThrowIfNull(arquivo);
        return arquivo.Situacao is SituacaoDoArquivoDoCandidato.Substituido or SituacaoDoArquivoDoCandidato.Retirado
            || _retirados.Contains(arquivo.Id);
    }

    /// <summary>
    /// As apresentações com ao menos um arquivo verificado, por exigência; uma conta uma vez, qualquer que seja o
    /// número de arquivos (frente e verso). Em verificação, recusado ou a reenviar não atende (UNI-REQ-0027). A
    /// chave de distinção é a própria apresentação, que distingue as ocorrências da exigência que conta distintas.
    /// </summary>
    public IReadOnlyDictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> ApresentacoesVerificadas() =>
        Arquivos
            .Where(static a => a.Situacao == SituacaoDoArquivoDoCandidato.Verificado)
            .Select(a => ApresentacaoDe(a))
            .DistinctBy(static p => p.Id)
            .GroupBy(static p => p.ExigenciaId)
            .ToDictionary(
                static g => g.Key,
                static g => (IReadOnlyList<ApresentacaoDocumento>)[.. g.Select(static p => new ApresentacaoDocumento(p.Id, p.Id.ToString("D"), p.MembroId))]);

    /// <summary>Os arquivos verificados, do mais antigo ao mais recente.</summary>
    public IReadOnlyList<ArquivoConfirmado> Verificados() =>
    [
        .. Arquivos
            .Where(static a => a.Situacao == SituacaoDoArquivoDoCandidato.Verificado)
            .OrderBy(static a => a.ConfirmadoEm)
            .ThenBy(static a => a.Id)
            .Select(a => new ArquivoConfirmado(
                a.Id, ApresentacaoDe(a).Id, ApresentacaoDe(a).ExigenciaId, ApresentacaoDe(a).MembroId,
                a.Formato, a.TamanhoBytes!.Value, a.HashSha256!, a.ConfirmadoEm!.Value)),
    ];

    /// <summary>
    /// Os arquivos confirmados em qualquer situação, como o candidato os enxerga, em ordem de confirmação. A posição de cada
    /// um (o "Arquivo N" do rótulo e do nome de download) conta dentro da mesma exigência e ocorrência.
    /// </summary>
    public IReadOnlyList<ArquivoDaApresentacaoDto> ParaOCandidato()
    {
        _ = Permissao;
        return
        [
            .. ArquivosComRotulo()
                .Select(item => ArquivoDaApresentacaoDto.De(item.Arquivo, ApresentacaoDe(item.Arquivo), item.Rotulo,
                    item.Arquivo.ApresentacaoId.HasValue && _retirados.Contains(item.Arquivo.Id), PodeRemover(item.Arquivo)))
                .OrderBy(static d => d.ConfirmadoEm)
                .ThenBy(static d => d.ArquivoId),
        ];
    }

    public string? NomeParaDownload(Guid arquivoId) => ArquivosComRotulo()
        .Where(item => item.Arquivo.Id == arquivoId)
        .Select(item => ArquivoDaApresentacaoDto.NomeDeDownload(item.Arquivo, ApresentacaoDe(item.Arquivo), item.Rotulo))
        .SingleOrDefault();

    private IEnumerable<(ArquivoDaApresentacao Arquivo, string Rotulo)> ArquivosComRotulo() => Arquivos
        .Where(static a => a.Situacao != SituacaoDoArquivoDoCandidato.Pendente)
        .GroupBy(a => (ApresentacaoDe(a).ExigenciaId, ApresentacaoDe(a).MembroId))
        .SelectMany(grupo => grupo.OrderBy(static a => a.ConfirmadoEm).ThenBy(static a => a.Id)
            .Select((a, indice) => (Arquivo: a, Rotulo: $"Arquivo {indice + 1}")));

    /// <summary>As exigências com arquivo em verificação e nenhum verificado: o envio espera o resultado (UNI-REQ-0028).</summary>
    public IReadOnlySet<(Guid ExigenciaId, string? OcorrenciaId)> EmVerificacao()
    {
        HashSet<Guid?> comVerificado = [.. Arquivos
            .Where(static a => a.Situacao == SituacaoDoArquivoDoCandidato.Verificado)
            .Select(static a => a.ApresentacaoId)];
        return Arquivos
            .Where(a => a.Situacao == SituacaoDoArquivoDoCandidato.EmVerificacao && !comVerificado.Contains(a.ApresentacaoId))
            .Select(a => (ApresentacaoDe(a).ExigenciaId, ApresentacaoDe(a).MembroId))
            .ToHashSet();
    }
}
