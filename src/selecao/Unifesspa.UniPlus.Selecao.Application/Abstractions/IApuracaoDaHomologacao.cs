namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Apura as propostas de homologação sem registrar decisões. A apuração só lê e não bloqueia o processo: quem grava
/// com base no resultado deve manter, durante a apuração e até confirmar a gravação, um bloqueio do processo que espere
/// a geração do envio, a importação do retorno e a resolução de conflitos do INEP. O bloqueio deve ser exclusivo do
/// processo e permitir linhas filhas (FOR NO KEY UPDATE), ou ser mais forte.
/// </summary>
/// <remarks>
/// O instante da apuração vem do chamador, lido depois de segurar a trava do processo: ele decide se o período de
/// inscrição já encerrou e é o mesmo que o chamador usa no resto da operação. A apuração não lê o relógio por conta própria.
/// </remarks>
public interface IApuracaoDaHomologacao
{
    /// <param name="ocorrencia">O item do edital e o ciclo que se apura.</param>
    /// <param name="numeroDaVersao">O número da versão da configuração cuja regra se apura.</param>
    /// <param name="inscricaoIds">As inscrições a apurar, ou nulo para todas as enviadas do processo.</param>
    /// <param name="instante">O instante da apuração, lido pelo chamador sob a trava do processo.</param>
    /// <param name="cancellationToken">Cancela a apuração.</param>
    Task<Result<PropostasDaHomologacao>> ApurarAsync(
        OcorrenciaDaHomologacao ocorrencia, int numeroDaVersao, IReadOnlyCollection<Guid>? inscricaoIds,
        DateTimeOffset instante, CancellationToken cancellationToken = default);

    /// <param name="ocorrencia">O item do edital e o ciclo que se apura.</param>
    /// <param name="numeroDaVersao">O número da versão da configuração cuja regra se apura.</param>
    /// <param name="inscricaoIds">As inscrições a apurar, ou nulo para todas as enviadas do processo.</param>
    /// <param name="instante">O instante da apuração, lido pelo chamador sob a trava do processo.</param>
    /// <param name="cancellationToken">Cancela a apuração.</param>
    Task<Result<ApuracaoParcialDaHomologacao>> ApurarComRecusasPorInscricaoAsync(
        OcorrenciaDaHomologacao ocorrencia, int numeroDaVersao, IReadOnlyCollection<Guid>? inscricaoIds,
        DateTimeOffset instante, CancellationToken cancellationToken = default);
}

/// <summary>
/// As propostas para uma ocorrência e a versão da configuração apurada, com os dados calculados pelo enquadramento que as
/// inscrições ainda não gravaram: quem efetiva uma decisão com base nas propostas os grava na mesma transação, pela
/// <see cref="IGravacaoDosDadosCalculadosDoEnquadramento"/> (ADR-0181).
/// </summary>
public sealed record PropostasDaHomologacao
{
    public PropostasDaHomologacao(OcorrenciaDaHomologacao ocorrencia, int versaoApurada, IReadOnlyList<PropostaDaInscricao> propostas,
        IReadOnlyList<DadoCalculadoAGravar> calculadosAGravar)
    {
        ArgumentNullException.ThrowIfNull(ocorrencia);
        ArgumentNullException.ThrowIfNull(propostas);
        ArgumentNullException.ThrowIfNull(calculadosAGravar);
        Ocorrencia = ocorrencia;
        VersaoApurada = versaoApurada;
        Propostas = Array.AsReadOnly(propostas.OrderBy(static proposta => proposta.InscricaoId).ToArray());
        CalculadosAGravar = Array.AsReadOnly(calculadosAGravar.OrderBy(static calculado => calculado.InscricaoId).ThenBy(static calculado => calculado.DadoCodigo, StringComparer.Ordinal).ToArray());
    }

    public OcorrenciaDaHomologacao Ocorrencia { get; }
    public int VersaoApurada { get; }
    public IReadOnlyList<PropostaDaInscricao> Propostas { get; }
    public IReadOnlyList<DadoCalculadoAGravar> CalculadosAGravar { get; }
    public IReadOnlyDictionary<Guid, IReadOnlyList<IReadOnlyList<string>>> DescricoesDasEvidencias =>
        Propostas.ToDictionary(static proposta => proposta.InscricaoId, static proposta =>
            (IReadOnlyList<IReadOnlyList<string>>)[.. proposta.Alternativas.Select(static alternativa =>
                (IReadOnlyList<string>)[.. alternativa.Select(static avaliacao => DescricaoDaEvidenciaDoInep.Descrever(avaliacao.Evidencia))])]);
    public bool TemCondicaoEmApuracao => Propostas.Any(static proposta => proposta.TemCondicaoEmApuracao);
}
