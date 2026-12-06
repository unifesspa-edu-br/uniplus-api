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

public sealed class RecusasDaAplicabilidadeDivergenteEntreOfertasTests
{
    [Fact]
    public void DuasModalidadesDivergentes_DevolveRecusasNaOrdemDasOcorrenciasComDefeito()
    {
        ConfiguracaoDeclarada configuracao = ApoioDasRecusasDeVagas.Configuracao(ApoioDasRecusasDeVagas.Ofertas(
            [Ampla(), AcaoAfirmativa("Z", PredicadoDnf.SemClausula), AcaoAfirmativa("A", PredicadoDnf.SemClausula)],
            [Ampla(), AcaoAfirmativa("A", ExigeTodos("DADO")), AcaoAfirmativa("Z", ExigeTodos("DADO"))]));
        IReadOnlyList<FieldError> recusas = RegrasDasModalidadesNasOfertas.RegraDeAplicabilidadeDivergenteEntreOfertas(configuracao.Vagas.DistribuicaoVagas);
        recusas.Select(r => (r.Field, r.Error.Code)).Should().Equal(
            ("distribuicaoVagas[1].modalidadeIds[1]", ProcessoSeletivoErrorCodes.RegraDeAplicabilidadeDivergente),
            ("distribuicaoVagas[1].modalidadeIds[2]", ProcessoSeletivoErrorCodes.RegraDeAplicabilidadeDivergente));
        ApoioDasRecusasDeVagas.Painel(configuracao, "modalidade_regra_de_aplicabilidade_divergente").Should().Be(recusas.Count == 0);
    }
    [Fact]
    public void MesmaDivergenciaEmDoisCursos_DevolveUmaRecusaNaPrimeiraOcorrenciaComDefeito()
    {
        ModalidadeSelecionada original = AcaoAfirmativa("X", PredicadoDnf.SemClausula);
        ModalidadeSelecionada divergente = AcaoAfirmativa("X", ExigeTodos("DADO"));
        ConfiguracaoDistribuicaoVagas[] ofertas = [Oferta([Ampla(), original], OfertaCursoDeTeste.Pedagogia),
            Oferta([Ampla(), divergente], OfertaCursoDeTeste.Medicina), Oferta([Ampla(), divergente], OfertaCursoDeTeste.Pedagogia)];
        RegrasDasModalidadesNasOfertas.RegraDeAplicabilidadeDivergenteEntreOfertas(ofertas)
            .Select(r => (r.Field, r.Error.Code)).Should().Equal(
                ("distribuicaoVagas[1].modalidadeIds[1]", ProcessoSeletivoErrorCodes.RegraDeAplicabilidadeDivergente));
    }

}
