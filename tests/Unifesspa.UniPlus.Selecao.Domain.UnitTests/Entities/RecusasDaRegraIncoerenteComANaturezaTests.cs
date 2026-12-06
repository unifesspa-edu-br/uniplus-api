namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados.ApoioDasModalidadesOfertadas;

public sealed class RecusasDaRegraIncoerenteComANaturezaTests
{
    [Fact]
    public void ModalidadesRepetidasEmCursos_DevolveUmaRecusaPorCodigoNaPrimeiraOcorrencia()
    {
        ModalidadeSelecionada cotaZ = CotaDaLei("Z", PredicadoDnf.SemClausula);
        ModalidadeSelecionada cotaA = CotaDaLei("A", PredicadoDnf.SemClausula);
        ConfiguracaoDeclarada configuracao = ApoioDasRecusasDeVagas.Configuracao(ApoioDasRecusasDeVagas.Ofertas([Ampla(), cotaZ, cotaA], [Ampla(), cotaZ]));
        IReadOnlyList<FieldError> recusas = RegrasDasModalidadesNasOfertas.RegraIncoerenteComANatureza(configuracao.Vagas.DistribuicaoVagas);
        recusas.Select(r => (r.Field, r.Error.Code)).Should().Equal(
            ("distribuicaoVagas[0].modalidadeIds[1]", ProcessoSeletivoErrorCodes.RegraIncoerenteComANatureza),
            ("distribuicaoVagas[0].modalidadeIds[2]", ProcessoSeletivoErrorCodes.RegraIncoerenteComANatureza));
        ApoioConformidadePublicabilidadeEstrutural.Painel(configuracao, "modalidade_regra_incoerente_com_a_natureza").Should().Be(recusas.Count == 0);
    }
}
