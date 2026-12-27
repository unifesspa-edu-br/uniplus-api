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
    private readonly IPermissaoParaAlterarArquivos? _permissao;

    public IPermissaoParaAlterarArquivos Permissao => _permissao ?? throw new InvalidOperationException("A permissão para alterar arquivos não foi carregada.");

    private ArquivosDaInscricao(IReadOnlyDictionary<Guid, IDocumentoDaInscricao> apresentacoes, IReadOnlyList<ArquivoDaApresentacao> arquivos, CorrecoesDaInscricao? correcoes, IReadOnlyDictionary<Guid, string> formularios, IPermissaoParaAlterarArquivos? permissao)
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
        IReadOnlyDictionary<Guid, IDocumentoDaInscricao> apresentacoes, IReadOnlyList<ArquivoDaApresentacao> arquivos, CorrecoesDaInscricao? correcoes, IReadOnlyDictionary<Guid, string> formularios, IPermissaoParaAlterarArquivos? permissao) =>
        new(apresentacoes, arquivos, correcoes, formularios, permissao);

    public ArquivosDaInscricao DosEnviados() =>
        new(this, [.. ArquivosQueContam()]);

    public ArquivosDaInscricao ParaOEnvio(DocumentosDaInscricao documentos, IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos) => new(this,
        [.. Arquivos.Where(a => a.ApresentacaoDaCorrecaoPendenteId is null
            || documentos.DosFormulariosAvaliados.Any(d => d.Documento.Id == ApresentacaoDe(a).ExigenciaId
                && d.OcorrenciaId == ApresentacaoDe(a).MembroId
                && (d.OcorrenciaId is null || (d.GrupoCodigo is { } grupo && grupos.TryGetValue(grupo, out IReadOnlyList<OcorrenciaDeGrupoInscricao>? ocorrencias)
                && ocorrencias.Any(o => o.Id == d.OcorrenciaId)))
                && d.Situacao is SituacaoDoDocumento.Pendente or SituacaoDoDocumento.Satisfeita))]);

    private IEnumerable<ArquivoDaApresentacao> ArquivosQueContam() => Arquivos.Where(arquivo => !JaSaiuDaInscricao(arquivo));

    private (Guid ExigenciaId, string? MembroId) ChaveDaApresentacao(ArquivoDaApresentacao arquivo)
    {
        IDocumentoDaInscricao apresentacao = ApresentacaoDe(arquivo);
        return (apresentacao.ExigenciaId, apresentacao.MembroId);
    }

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

    public IReadOnlySet<string> FormulariosComArquivoAlterado() => Arquivos
        .Where(arquivo => _retirados.Contains(arquivo.Id) ||
            (arquivo.ApresentacaoDaCorrecaoPendenteId.HasValue && arquivo.Situacao != SituacaoDoArquivoDoCandidato.Pendente))
        .Select(FormularioDe).OfType<string>().ToHashSet(StringComparer.Ordinal);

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
    /// Apresentações da mesma exigência e ocorrência contam uma vez, inclusive quando há correção pendente.
    /// </summary>
    public IReadOnlyDictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> ApresentacoesVerificadas() =>
        ArquivosQueContam()
            .Where(static a => a.Situacao == SituacaoDoArquivoDoCandidato.Verificado)
            .DistinctBy(ChaveDaApresentacao)
            .Select(ApresentacaoDe)
            .GroupBy(static p => p.ExigenciaId)
            .ToDictionary(
                static g => g.Key,
                static g => (IReadOnlyList<ApresentacaoDocumento>)[.. g.Select(static p => new ApresentacaoDocumento(p.Id, p.Id.ToString("D"), p.MembroId))]);

    /// <summary>Os arquivos verificados, do mais antigo ao mais recente.</summary>
    public IReadOnlyList<ArquivoConfirmado> Verificados() =>
    [
        .. ArquivosQueContam()
            .Where(static a => a.Situacao == SituacaoDoArquivoDoCandidato.Verificado)
            .OrderBy(static a => a.ConfirmadoEm)
            .ThenBy(static a => a.Id)
            .Select(a => new ArquivoConfirmado(
                a.Id, ApresentacaoDe(a).Id, ApresentacaoDe(a).ExigenciaId, ApresentacaoDe(a).MembroId,
                a.Formato, a.TamanhoBytes!.Value, a.HashSha256!, a.ConfirmadoEm!.Value)),
    ];

    /// <summary>Os arquivos verificados que contam, com o mesmo rótulo com que o candidato os vê.</summary>
    internal IEnumerable<(ArquivoDaApresentacao Arquivo, string Rotulo)> VerificadosComRotulo() => ArquivosComRotulo()
        .Where(item => item.Arquivo.Situacao == SituacaoDoArquivoDoCandidato.Verificado && !JaSaiuDaInscricao(item.Arquivo));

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
        .Select(item => ArquivoDaApresentacaoDto.NomeDeDownload(item.Arquivo, ApresentacaoDe(item.Arquivo).NomeDoDocumento, item.Rotulo))
        .SingleOrDefault();

    private IEnumerable<(ArquivoDaApresentacao Arquivo, string Rotulo)> ArquivosComRotulo() => Arquivos
        .Where(static a => a.Situacao != SituacaoDoArquivoDoCandidato.Pendente)
        .GroupBy(ChaveDaApresentacao)
        .SelectMany(Numerar);

    /// <summary>"Arquivo N": a posição entre os arquivos confirmados do mesmo documento, por ordem de confirmação.</summary>
    internal static IEnumerable<(ArquivoDaApresentacao Arquivo, string Rotulo)> Numerar(IEnumerable<ArquivoDaApresentacao> doMesmoDocumento) =>
        doMesmoDocumento.OrderBy(static a => a.ConfirmadoEm).ThenBy(static a => a.Id)
            .Select(static (a, indice) => (Arquivo: a, Rotulo: $"Arquivo {indice + 1}"));

    /// <summary>As exigências com arquivo anexado ainda não aceito.</summary>
    public IReadOnlySet<(Guid ExigenciaId, string? OcorrenciaId)> AnexadosSemAceite() => ArquivosQueContam()
        .Where(static a => a.Situacao is SituacaoDoArquivoDoCandidato.EmVerificacao
            or SituacaoDoArquivoDoCandidato.Recusado or SituacaoDoArquivoDoCandidato.ReenvioNecessario)
        .Select(ChaveDaApresentacao)
        .ToHashSet();

    /// <summary>As exigências com arquivo em verificação e nenhum verificado: o envio espera o resultado (UNI-REQ-0028).</summary>
    public IReadOnlySet<(Guid ExigenciaId, string? OcorrenciaId)> EmVerificacao()
    {
        HashSet<(Guid ExigenciaId, string? MembroId)> comVerificado = [.. ArquivosQueContam()
            .Where(static a => a.Situacao == SituacaoDoArquivoDoCandidato.Verificado)
            .Select(ChaveDaApresentacao)];
        return ArquivosQueContam()
            .Where(a => a.Situacao == SituacaoDoArquivoDoCandidato.EmVerificacao && !comVerificado.Contains(ChaveDaApresentacao(a)))
            .Select(ChaveDaApresentacao)
            .ToHashSet();
    }
}
