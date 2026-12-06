namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados.ApoioDasModalidadesOfertadas;

public sealed class ConformidadeDasRecusasDeVagasTests
{
    [Fact]
    public void DistribuicaoSemProblemas_ListasVaziasEPainelVerde()
    {
        ConfiguracaoDeclarada configuracao = ApoioDasRecusasDeVagas.Configuracao(ApoioDasRecusasDeVagas.Ofertas([Ampla()], [Ampla()]));
        RegrasDasModalidadesNasOfertas.RegraIncoerenteComANatureza(configuracao.Vagas.DistribuicaoVagas).Should().BeEmpty();
        RegrasDasModalidadesNasOfertas.RemanejamentoIncoerenteComANatureza(configuracao.Vagas.DistribuicaoVagas).Should().BeEmpty();
        RegrasDasModalidadesNasOfertas.RegraDeAplicabilidadeDivergenteEntreOfertas(configuracao.Vagas.DistribuicaoVagas).Should().BeEmpty();
        ExclusividadeEntreCotaEAcaoAfirmativa.RecusasDaExclusividadeEntreCotaEAcaoAfirmativa(configuracao).Should().BeEmpty();
        ApoioConformidadePublicabilidadeEstrutural.Painel(configuracao, "modalidade_regra_incoerente_com_a_natureza").Should().BeTrue();
        ApoioConformidadePublicabilidadeEstrutural.Painel(configuracao, "modalidade_remanejamento_incoerente_com_a_natureza").Should().BeTrue();
        ApoioConformidadePublicabilidadeEstrutural.Painel(configuracao, "modalidade_regra_de_aplicabilidade_divergente").Should().BeTrue();
        ApoioConformidadePublicabilidadeEstrutural.Painel(configuracao, "derivacao_cota_e_acao_afirmativa_juntas").Should().BeTrue();
    }
}
