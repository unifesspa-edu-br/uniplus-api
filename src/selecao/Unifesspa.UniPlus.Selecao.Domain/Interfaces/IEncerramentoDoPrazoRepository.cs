namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Entities;

using ValueObjects;

public interface IEncerramentoDoPrazoRepository
{
    Task<IReadOnlyList<Guid>> ListarProcessosAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<Guid>> ListarPreenchimentosAsync(Guid processoId, string formulario, DateTimeOffset fim, int limite, CancellationToken cancellationToken);

    /// <summary>Os processos em que alguém enviou formulário de uma convocação ainda não encerrado.</summary>
    Task<IReadOnlyList<Guid>> ListarProcessosDasConvocacoesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Se há, no processo, envio do formulário por convocação feito até o fim dado e ainda não encerrado. Responde sem ler as
    /// convocações, para a chamada já encerrada não custar leitura; quem escolhe os envios é
    /// <see cref="ListarPreenchimentosDasConvocacoesAsync"/>.
    /// </summary>
    Task<bool> TemEnvioDeConvocacaoAsync(Guid processoId, string formulario, DateTimeOffset fim, CancellationToken cancellationToken);

    /// <summary>Os envios do formulário feitos pelas convocações dadas e ainda não encerrados, até o limite.</summary>
    Task<IReadOnlyList<Guid>> ListarPreenchimentosDasConvocacoesAsync(
        Guid processoId, string formulario, IReadOnlyCollection<Guid> convocacoes, int limite, CancellationToken cancellationToken);

    /// <summary>O envio da inscrição ou de uma convocação, com o último comprovante dele.</summary>
    Task<ContextoDoEncerramento?> ObterAsync(Guid preenchimentoId, CancellationToken cancellationToken);
    void MarcarEncerrado(Guid preenchimentoId, DateTimeOffset fim);
}

public sealed record ContextoDoEncerramento(
    Guid InscricaoId, Guid ProcessoId, string FormularioCodigo, int Revisao, DateTimeOffset? PrazoEncerradoNoFim,
    IReadOnlyList<ApresentacaoDeDocumento> Documentos, IReadOnlyList<ArquivoDaApresentacao> Arquivos,
    IReadOnlyList<DocumentoDoComprovante> Comprovante)
{
    /// <summary>A convocação que enviou o formulário; nula no envio da inscrição.</summary>
    public Guid? ConvocacaoId { get; init; }
}
