namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que a pessoa preenche para uma convocação, separado do que preencheu como parte da inscrição (ADR-0187).</summary>
public interface IPreenchimentoDaConvocacaoRepository
{
    /// <summary>
    /// A situação de cada formulário que a pessoa já guardou ou enviou em alguma convocação da inscrição. O que ela preenche por outro
    /// motivo, como o reenvio pedido pela banca, fica fora.
    /// </summary>
    Task<IReadOnlyList<SituacaoDoPreenchimentoDaConvocacao>> ListarSituacoesAsync(Guid inscricaoId, CancellationToken cancellationToken);

    /// <summary>A situação de cada formulário que foi guardado ou enviado nas convocações informadas, numa leitura só.</summary>
    Task<IReadOnlyList<SituacaoDoPreenchimentoDaConvocacao>> ListarSituacoesDasConvocacoesAsync(
        IReadOnlyCollection<Guid> convocacaoIds, CancellationToken cancellationToken);

    /// <summary>
    /// O que há guardado, em convocações, dos formulários informados: as respostas e as pessoas, que valem para a inscrição e
    /// podem ter sido guardadas em outra convocação, e os aceites da convocação informada.
    /// </summary>
    Task<PreenchimentoDoCandidato> ObterConteudoAsync(
        Guid inscricaoId, IReadOnlyCollection<string> formularioCodigos, Guid convocacaoId, CancellationToken cancellationToken);

    /// <summary>
    /// Leva ao banco o rascunho do formulário. Quem chama já avançou a revisão da inscrição
    /// (<see cref="IInscricaoRepository.TentarAvancarRevisaoAsync"/>): é ela que impede duas gravações ao mesmo tempo, e as
    /// linhas atuais só se leem depois.
    /// </summary>
    Task GravarRascunhoAsync(PreenchimentoDaConvocacao preenchimento, CancellationToken cancellationToken);

    /// <summary>
    /// Leva ao banco o formulário enviado e o marca como enviado. A primeira vez guarda quando e por quem; o novo envio só muda o
    /// conteúdo. O que mudou nas respostas vai para o histórico (ADR-0141). Vale a mesma ordem de <see cref="GravarRascunhoAsync"/>.
    /// </summary>
    /// <returns>O identificador do preenchimento.</returns>
    Task<Guid> GravarEnvioAsync(PreenchimentoDaConvocacao preenchimento, CancellationToken cancellationToken);

    /// <summary>
    /// O identificador do preenchimento do formulário nesta convocação, criado sem respostas quando ainda não existe. Quem chama
    /// já avançou a revisão da inscrição, como em <see cref="GravarRascunhoAsync"/>.
    /// </summary>
    Task<Guid> ObterOuCriarAsync(
        Guid inscricaoId, ConvocacaoDoPreenchimento convocacao, string formularioCodigo, CancellationToken cancellationToken);
}
