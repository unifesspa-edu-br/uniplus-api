namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Grava e lê os recursos apresentados. As respostas são guardadas cifradas e devolvidas decifradas.</summary>
public interface IRecursosApresentados
{
    /// <summary>A chave que impede dois recursos da mesma inscrição no mesmo prazo.</summary>
    public const string ChaveDaInscricaoNoPrazo = "ux_recursos_apresentados_inscricao_prazo";

    /// <summary>A chave que impede duas versões com o mesmo número no mesmo recurso.</summary>
    public const string ChaveDoNumeroDaVersao = "ux_versoes_do_recurso_recurso_numero";

    Task AdicionarAsync(RecursoApresentado recurso, CancellationToken cancellationToken = default);

    /// <summary>Acrescenta ao recurso já gravado a versão nova e as decisões que entraram com ela.</summary>
    Task AcrescentarVersaoAsync(RecursoApresentado recurso, VersaoDoRecurso versao, CancellationToken cancellationToken = default);

    /// <summary>Acrescenta os arquivos das versões que reenviam documento não aceito, na mesma gravação delas.</summary>
    void AdicionarReenviados(IReadOnlyList<DocumentoReenviadoNoRecurso> documentos);

    Task<RecursoApresentado?> ObterAsync(Guid inscricaoId, Guid prazoDeRecursoId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RecursoApresentado>> ListarDaInscricaoAsync(Guid inscricaoId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Os recursos da inscrição que contestam alguma das decisões informadas, na ordem em que foram apresentados. Só a última versão
    /// de cada um volta decifrada, e ler o conteúdo de outra lança exceção.
    /// </summary>
    Task<IReadOnlyList<RecursoApresentado>> ListarDasDecisoesAsync(
        Guid inscricaoId, IReadOnlyCollection<Guid> decisaoRecorridaIds, CancellationToken cancellationToken = default);
}
