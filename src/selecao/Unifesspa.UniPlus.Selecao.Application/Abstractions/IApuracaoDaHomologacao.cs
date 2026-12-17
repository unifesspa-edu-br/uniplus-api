namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Apura as propostas de homologação sem registrar decisões.</summary>
public interface IApuracaoDaHomologacao
{
    Task<Result<PropostasDaHomologacao>> ApurarAsync(
        OcorrenciaDaHomologacao ocorrencia, int numeroDaVersao, IReadOnlyCollection<Guid>? inscricaoIds,
        CancellationToken cancellationToken = default);
}

/// <summary>As propostas para uma ocorrência e a versão da configuração apurada.</summary>
public sealed record PropostasDaHomologacao
{
    public PropostasDaHomologacao(OcorrenciaDaHomologacao ocorrencia, int versaoApurada, IReadOnlyList<PropostaDaInscricao> propostas)
    {
        ArgumentNullException.ThrowIfNull(ocorrencia);
        ArgumentNullException.ThrowIfNull(propostas);
        Ocorrencia = ocorrencia;
        VersaoApurada = versaoApurada;
        Propostas = Array.AsReadOnly(propostas.OrderBy(static proposta => proposta.InscricaoId).ToArray());
    }

    public OcorrenciaDaHomologacao Ocorrencia { get; }
    public int VersaoApurada { get; }
    public IReadOnlyList<PropostaDaInscricao> Propostas { get; }
    public bool TemCondicaoEmApuracao => Propostas.Any(static proposta => proposta.TemCondicaoEmApuracao);
}
