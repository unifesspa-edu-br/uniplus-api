namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que a pessoa preenche para uma convocação, separado do que preencheu como parte da inscrição (ADR-0187).</summary>
public interface IPreenchimentoDaConvocacaoRepository
{
    /// <summary>A situação de cada formulário que a pessoa já guardou ou enviou em alguma convocação da inscrição.</summary>
    Task<IReadOnlyList<SituacaoDoPreenchimentoDaConvocacao>> ListarSituacoesAsync(Guid inscricaoId, CancellationToken cancellationToken);

    /// <summary>
    /// O que há guardado, em convocações, dos formulários informados: as respostas e as pessoas, que valem para a inscrição e
    /// podem ter sido guardadas em outra convocação, e os aceites da convocação informada.
    /// </summary>
    Task<PreenchimentoDoCandidato> ObterConteudoAsync(
        Guid inscricaoId, IReadOnlyCollection<string> formularioCodigos, Guid convocacaoId, CancellationToken cancellationToken);
}
