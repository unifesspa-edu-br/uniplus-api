namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.VagasDoDocumentoDeTeste;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;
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
        ApoioDasRecusasDeVagas.Painel(configuracao, "modalidade_regra_incoerente_com_a_natureza").Should().BeTrue();
        ApoioDasRecusasDeVagas.Painel(configuracao, "modalidade_remanejamento_incoerente_com_a_natureza").Should().BeTrue();
        ApoioDasRecusasDeVagas.Painel(configuracao, "modalidade_regra_de_aplicabilidade_divergente").Should().BeTrue();
        ApoioDasRecusasDeVagas.Painel(configuracao, "derivacao_cota_e_acao_afirmativa_juntas").Should().BeTrue();
    }
}
