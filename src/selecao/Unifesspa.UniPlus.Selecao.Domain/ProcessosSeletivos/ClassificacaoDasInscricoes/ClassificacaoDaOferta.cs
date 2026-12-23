namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;

/// <summary>A classificação de uma oferta de curso.</summary>
/// <param name="Participacoes">Por posição e, depois, as pessoas eliminadas por número de inscrição.</param>
/// <param name="Vagas">Na ordem em que as modalidades são ocupadas.</param>
/// <param name="Preenchidas">Primeiro as vagas de quem tem o curso como 1ª opção e, depois, as de quem o tem como 2ª.</param>
/// <param name="Disputa">A disputa que interrompeu a ocupação; nula quando ela não parou por empate nesta oferta.</param>
public sealed record ClassificacaoDaOferta(
    Guid OfertaCursoOrigemId,
    IReadOnlyList<ParticipacaoNaClassificacao> Participacoes,
    IReadOnlyList<VagasDaModalidadeNoCalculo> Vagas,
    IReadOnlyList<VagaPreenchida> Preenchidas,
    VagasEmDisputa? Disputa)
{
    // A disputa vem antes: ela também deixa vagas não calculadas, mas a causa está nesta oferta.
    public SituacaoDaOfertaNoCalculo Situacao => this switch
    {
        { Disputa: not null } => SituacaoDaOfertaNoCalculo.InterrompidaPorEmpate,
        _ when Vagas.Any(static vagas => vagas.NaoCalculadas > 0) => SituacaoDaOfertaNoCalculo.DependeDeOutraOferta,
        _ => SituacaoDaOfertaNoCalculo.Concluida,
    };
}
