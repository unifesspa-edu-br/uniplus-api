namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ListaDeEspera;

/// <summary>
/// A colocação de uma pessoa na lista de espera de uma modalidade da oferta, num cálculo registrado. O empate sem critério está na
/// participação dela.
/// </summary>
public sealed class ColocacaoNaListaDoCalculo
{
    public Guid CalculoId { get; private init; }
    public Guid OfertaCursoOrigemId { get; private init; }
    public string Modalidade { get; private init; } = null!;

    /// <summary>A partir de 1, sem falha nem repetição na modalidade, inclusive entre pessoas empatadas.</summary>
    public int Colocacao { get; private init; }

    public Guid InscricaoId { get; private init; }

    private ColocacaoNaListaDoCalculo()
    {
    }

    internal static ColocacaoNaListaDoCalculo Registrar(ParticipacaoNoCalculo participacao, string modalidade, ColocacaoNaListaDeEspera colocacao)
    {
        ArgumentNullException.ThrowIfNull(participacao);
        ArgumentException.ThrowIfNullOrWhiteSpace(modalidade);
        ArgumentNullException.ThrowIfNull(colocacao);
        return new()
        {
            CalculoId = participacao.CalculoId,
            OfertaCursoOrigemId = participacao.OfertaCursoOrigemId,
            Modalidade = modalidade,
            Colocacao = colocacao.Colocacao,
            InscricaoId = participacao.InscricaoId,
        };
    }
}
