namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Entities;

using ValueObjects;

public interface IEncerramentoDoPrazoRepository
{
    Task<IReadOnlyList<Guid>> ListarProcessosAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<Guid>> ListarPreenchimentosAsync(Guid processoId, string formulario, DateTimeOffset fim, int limite, CancellationToken cancellationToken);
    Task<ContextoDoEncerramento?> ObterAsync(Guid preenchimentoId, CancellationToken cancellationToken);
    void MarcarEncerrado(Guid preenchimentoId, DateTimeOffset fim);
}

public sealed record ContextoDoEncerramento(
    Guid InscricaoId, Guid ProcessoId, string FormularioCodigo, int Revisao, DateTimeOffset? PrazoEncerradoNoFim,
    IReadOnlyList<ApresentacaoDeDocumento> Documentos, IReadOnlyList<ArquivoDaApresentacao> Arquivos,
    IReadOnlyList<DocumentoDoComprovante> Comprovante);
