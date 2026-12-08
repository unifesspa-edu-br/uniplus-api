namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;

using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Os itens do painel sobre a distribuição de vagas, a exclusividade de cota e ação afirmativa e o grafo de dependência.</summary>
internal static class ItensDaDistribuicaoDeVagas
{
    internal static IReadOnlyList<ItemConformidade> Avaliar(ConfiguracaoDeclarada configuracao) =>
    [
        new ItemConformidade("modalidade_regra_de_aplicabilidade_divergente", DimensaoConformidade.DistribuicaoVagas, "Modalidades: cada modalidade tem a mesma regra de aplicabilidade em todos os cursos", RegrasDasModalidadesNasOfertas.RegraDeAplicabilidadeDivergenteEntreOfertas(configuracao.Vagas.DistribuicaoVagas, configuracao.Origem).Count == 0),
        new ItemConformidade("modalidade_regra_incoerente_com_a_natureza", DimensaoConformidade.DistribuicaoVagas, "Modalidades: a regra de cada cota da lei exige a opção pelas cotas, e a de cada ação afirmativa a recusa, salvo a reserva de vagas para pessoa com deficiência, que não a cita", RegrasDasModalidadesNasOfertas.RegraIncoerenteComANatureza(configuracao.Vagas.DistribuicaoVagas, configuracao.Origem).Count == 0),
        new ItemConformidade("modalidade_remanejamento_incoerente_com_a_natureza", DimensaoConformidade.DistribuicaoVagas, "Modalidades: a ampla concorrência não remaneja as vagas ociosas, e cada ação afirmativa as remaneja para um destino único ou para o par", RegrasDasModalidadesNasOfertas.RemanejamentoIncoerenteComANatureza(configuracao.Vagas.DistribuicaoVagas, configuracao.Origem).Count == 0),
        new ItemConformidade("modalidade_cotas_da_lei_diferentes_entre_ofertas", DimensaoConformidade.DistribuicaoVagas, "Modalidades: todos os cursos ofertam as mesmas cotas da lei", PendenciasDaDistribuicaoDeVagas.PendenciaDasCotasDaLeiEntreOfertas(configuracao) is null),
        new ItemConformidade("derivacao_cota_e_acao_afirmativa_juntas", DimensaoConformidade.ColetaDeDados, "Modalidades: quem concorre a cota da lei não concorre a outra ação afirmativa além da reserva de vagas para pessoa com deficiência", ExclusividadeEntreCotaEAcaoAfirmativa.RecusasDaExclusividadeEntreCotaEAcaoAfirmativa(configuracao).Count == 0),
        new ItemConformidade("grafo_dependencia_com_ciclo", DimensaoConformidade.ColetaDeDados, "Grafo de dependência conjunto: sem ciclo", PendenciasDosDados.PendenciasDoGrafoConjunto(configuracao).Count == 0),
    ];
}
