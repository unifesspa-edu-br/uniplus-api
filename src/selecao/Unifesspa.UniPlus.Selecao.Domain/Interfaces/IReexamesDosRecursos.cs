namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using System.Linq.Expressions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;

/// <summary>Um arquivo reenviado no recurso e o documento que ele reenvia.</summary>
public sealed record ArquivoReenviado(DocumentoReenviadoNoRecurso Documento, ArquivoDaApresentacao Arquivo)
{
    /// <summary>O arquivo que a verificação de segurança não recusou, verificado ou ainda em verificação.</summary>
    /// <remarks>O arquivo retirado perde a situação que tinha: só o verificado conserva a chave definitiva.</remarks>
    public static Expression<Func<ArquivoDaApresentacao, bool>> SemRecusa => static arquivo =>
        arquivo.Situacao == SituacaoDoArquivoDoCandidato.EmVerificacao
        || (arquivo.ChaveDefinitiva != null && arquivo.MotivoDaRecusa == null);

    public SituacaoDoArquivoNoReexame Situacao => this switch
    {
        { Verificado: true } => SituacaoDoArquivoNoReexame.Verificado,
        { EmVerificacao: true } => SituacaoDoArquivoNoReexame.EmVerificacao,
        _ when Arquivo.ResultadoDaVerificacao() == SituacaoDoArquivoDoCandidato.Recusado => SituacaoDoArquivoNoReexame.Recusado,
        _ => SituacaoDoArquivoNoReexame.NaoRecebido,
    };

    internal bool Verificado => Arquivo.ResultadoDaVerificacao() == SituacaoDoArquivoDoCandidato.Verificado;

    internal bool EmVerificacao => Arquivo.Situacao == SituacaoDoArquivoDoCandidato.EmVerificacao;
}

/// <summary>Um documento a reexaminar: a exigência de uma pessoa da família, com os arquivos dela que passaram pela verificação.</summary>
public sealed record DocumentoDoReexame(
    DocumentoReenviadoNoRecurso Documento, SituacaoDoDocumentoNoReexame Situacao, IReadOnlyList<ArquivoDaApresentacao> Verificados)
{
    /// <summary>Se o documento ainda espera a conclusão da banca, agora ou quando a verificação do arquivo terminar.</summary>
    public bool PorConcluir =>
        Situacao is SituacaoDoDocumentoNoReexame.Pendente or SituacaoDoDocumentoNoReexame.AguardandoVerificacao;

    /// <summary>Os documentos reenviados, cada um com a situação dele.</summary>
    public static IReadOnlyList<DocumentoDoReexame> Agrupar(
        IReadOnlyList<ArquivoReenviado> arquivos, IReadOnlyCollection<ReexameDeDocumento> conclusoes)
    {
        ArgumentNullException.ThrowIfNull(arquivos);
        ArgumentNullException.ThrowIfNull(conclusoes);
        HashSet<(Guid, Guid, string?, Guid)> concluidos = [.. conclusoes.Select(static conclusao =>
            (conclusao.VersaoDoRecursoId, conclusao.ExigenciaId, conclusao.OcorrenciaId, conclusao.BancaId))];

        return [.. arquivos
            .GroupBy(static arquivo => (arquivo.Documento.VersaoDoRecursoId, arquivo.Documento.ExigenciaId,
                arquivo.Documento.OcorrenciaId, arquivo.Documento.BancaId))
            .Select(grupo => De([.. grupo], concluidos.Contains(grupo.Key)))];
    }

    /// <summary>A última conclusão, quando não há documento por concluir.</summary>
    public static DateTimeOffset? ConcluidoEm(
        IReadOnlyList<DocumentoDoReexame> documentos, IReadOnlyCollection<ReexameDeDocumento> conclusoes) =>
        SituacaoDoConjunto(documentos) == SituacaoDoReexame.Concluido
            ? conclusoes.Max(static conclusao => (DateTimeOffset?)conclusao.ConcluidoEm)
            : null;

    /// <summary>A situação do reexame inteiro, pelas dos documentos.</summary>
    public static SituacaoDoReexame SituacaoDoConjunto(IReadOnlyList<DocumentoDoReexame> documentos)
    {
        ArgumentNullException.ThrowIfNull(documentos);
        if (documentos.Any(static documento => documento.Situacao == SituacaoDoDocumentoNoReexame.Pendente))
        {
            return SituacaoDoReexame.Pendente;
        }

        return documentos.Any(static documento => documento.Situacao == SituacaoDoDocumentoNoReexame.AguardandoVerificacao)
            ? SituacaoDoReexame.AguardandoVerificacao
            : SituacaoDoReexame.Concluido;
    }

    private static DocumentoDoReexame De(IReadOnlyList<ArquivoReenviado> arquivos, bool concluido)
    {
        ArquivoDaApresentacao[] verificados = [.. arquivos.Where(static arquivo => arquivo.Verificado).Select(static arquivo => arquivo.Arquivo)];
        SituacaoDoDocumentoNoReexame situacao = concluido
            ? SituacaoDoDocumentoNoReexame.Concluido
            : Pendencia(arquivos.Any(static arquivo => arquivo.EmVerificacao), verificados.Length > 0);

        return new(arquivos[0].Documento, situacao, verificados);
    }

    private static SituacaoDoDocumentoNoReexame Pendencia(bool emVerificacao, bool temVerificado)
    {
        if (emVerificacao)
        {
            return SituacaoDoDocumentoNoReexame.AguardandoVerificacao;
        }

        return temVerificado ? SituacaoDoDocumentoNoReexame.Pendente : SituacaoDoDocumentoNoReexame.NaoReexaminado;
    }
}

/// <summary>O que uma banca tem a reexaminar num recurso: os arquivos que a última versão dele reenviou para ela.</summary>
/// <param name="ProcessoSeletivoId">O processo do recurso.</param>
/// <param name="FimDoPrazo">O instante, exclusivo, em que o prazo do recurso termina.</param>
/// <param name="Cadastro">O cadastro em que a banca não aceitou os documentos.</param>
/// <param name="Arquivos">Os arquivos reenviados para a banca.</param>
public sealed record ReexameDoRecurso(
    Guid ProcessoSeletivoId, DateTimeOffset FimDoPrazo, CadastroRecebido Cadastro, IReadOnlyList<ArquivoReenviado> Arquivos)
{
    /// <summary>O prazo em que o recurso foi apresentado.</summary>
    public required Guid PrazoDeRecursoId { get; init; }

    /// <summary>
    /// Há o que reexaminar quando o prazo do recurso acabou e a última versão reenviou para a banca arquivo que a verificação não
    /// recusou, qualquer que seja a decisão contestada.
    /// </summary>
    public static Expression<Func<PrazoDeRecurso, bool>> PrazoEncerrado(DateTimeOffset agora) => prazo => prazo.FimExclusivo <= agora;

    public IReadOnlyList<DocumentoDoReexame> Documentos(IReadOnlyCollection<ReexameDeDocumento> conclusoes) =>
        DocumentoDoReexame.Agrupar(Arquivos, conclusoes);
}

/// <summary>Um recurso na lista de reexames da banca.</summary>
public sealed record ReexameNaLista(Guid RecursoId, Guid InscricaoId, DateTimeOffset FimDoPrazo,
    IReadOnlyList<ArquivoReenviado> Arquivos, IReadOnlyList<ReexameDeDocumento> Conclusoes)
{
    public required Guid ChamadaId { get; init; }

    public required NumeroDaChamada NumeroDaChamada { get; init; }
}

public sealed record PaginaDeReexames(IReadOnlyList<ReexameNaLista> Itens, (string SortKey, Guid Id)? Anterior,
    (string SortKey, Guid Id)? Proximo, int? Total);

/// <summary>Os arquivos reenviados e as conclusões das versões de recurso.</summary>
public sealed record ReexamesDasVersoes(IReadOnlyList<ArquivoReenviado> Arquivos, IReadOnlyList<ReexameDeDocumento> Conclusoes)
{
    public override string ToString() => nameof(ReexamesDasVersoes);
}

public interface IReexamesDosRecursos
{
    /// <summary>O cadastro de onde veio a recusa do documento.</summary>
    Task<CadastroRecebido> ObterCadastroDaRecusaAsync(Guid itemDoParecerId, CancellationToken cancellationToken = default);

    /// <summary>Os arquivos e as conclusões das versões informadas, de todas as bancas.</summary>
    Task<ReexamesDasVersoes> ListarDasVersoesAsync(
        IReadOnlyCollection<Guid> versaoDoRecursoIds, CancellationToken cancellationToken = default);

    /// <returns>O que a banca tem a reexaminar no recurso, ou nulo quando nada há a reexaminar no instante informado.</returns>
    Task<ReexameDoRecurso?> ObterAsync(Guid bancaId, Guid recursoId, DateTimeOffset agora, CancellationToken cancellationToken = default);

    /// <summary>Os recursos do processo que têm o que a banca reexaminar no instante informado.</summary>
    Task<PaginaDeReexames> ListarAsync(Guid processoSeletivoId, Guid bancaId, DateTimeOffset agora, PaginaPedida pagina,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Quantos recursos têm documento que a banca ainda não reexaminou, com o prazo encerrado ou não: vale a última versão do recurso,
    /// com arquivo não recusado, mesmo que ainda em verificação. O recurso de inscrição cancelada não conta.
    /// </summary>
    Task<int> ContarSemConclusaoNaBancaAsync(Guid bancaId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ReexameDeDocumento>> ListarConclusoesAsync(
        Guid versaoDoRecursoId, Guid bancaId, CancellationToken cancellationToken = default);

    /// <summary>As decisões do parecer que não aceitaram os documentos, ainda cifradas.</summary>
    Task<IReadOnlyList<ItemDoParecer>> ListarRecusasAsync(
        IReadOnlyCollection<Guid> itemDoParecerIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// Quantos documentos o recurso de cada decisão recorrida tem por concluir no instante informado, somadas todas as bancas, pela
    /// mesma regra de prazo e de última versão dos reexames de uma banca. Fica de fora a decisão cujo recurso nada tem por concluir.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, int>> ContarPorConcluirAsync(
        IReadOnlyCollection<Guid> decisaoRecorridaIds, DateTimeOffset agora, CancellationToken cancellationToken = default);

    void Adicionar(IReadOnlyList<ReexameDeDocumento> conclusoes);
}
