namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

/// <summary>
/// O que aconteceu com as vagas de uma modalidade da oferta num cálculo registrado. As ofertadas são a soma das outras quatro quantidades.
/// </summary>
public sealed class VagasDaOfertaNoCalculo
{
    public Guid CalculoId { get; private init; }
    public Guid OfertaCursoOrigemId { get; private init; }
    public string Modalidade { get; private init; } = null!;
    public int Ofertadas { get; private init; }
    public int Preenchidas { get; private init; }
    public int SemCandidato { get; private init; }
    public int EmDisputa { get; private init; }
    public int NaoCalculadas { get; private init; }

    /// <summary>A modalidade pela qual as pessoas empatadas concorrem às vagas em disputa; nula sem disputa.</summary>
    public string? ModalidadeUtilizadaNaDisputa { get; private init; }

    private VagasDaOfertaNoCalculo()
    {
    }

    internal static VagasDaOfertaNoCalculo Registrar(OfertaDoCalculo oferta, VagasDaModalidadeNoCalculo vagas)
    {
        ArgumentNullException.ThrowIfNull(oferta);
        ArgumentNullException.ThrowIfNull(vagas);
        return new()
        {
            CalculoId = oferta.CalculoId,
            OfertaCursoOrigemId = oferta.OfertaCursoOrigemId,
            Modalidade = vagas.Modalidade,
            Ofertadas = vagas.Ofertadas,
            Preenchidas = vagas.Preenchidas,
            SemCandidato = vagas.SemCandidato,
            EmDisputa = vagas.EmDisputa,
            NaoCalculadas = vagas.NaoCalculadas,
            ModalidadeUtilizadaNaDisputa = vagas.ModalidadeUtilizadaNaDisputa,
        };
    }
}
