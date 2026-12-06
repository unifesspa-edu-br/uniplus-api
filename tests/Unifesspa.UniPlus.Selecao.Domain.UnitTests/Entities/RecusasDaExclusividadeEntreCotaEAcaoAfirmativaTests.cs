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

public sealed class RecusasDaExclusividadeEntreCotaEAcaoAfirmativaTests
{
    [Fact]
    public void DoisParesPossiveis_DevolveNaOrdemDoDocumento()
    {
        ConfiguracaoDeclarada configuracao = ApoioDasRecusasDeVagas.Configuracao(ApoioDasRecusasDeVagas.Ofertas(
            [Ampla(), CotaDaLei("Z", Exige((OpcaoPelasCotasDaLei.Dado, true))), CotaDaLei("A", Exige((OpcaoPelasCotasDaLei.Dado, true))), AcaoAfirmativa("X", PredicadoDnf.SemClausula)],
            [Ampla(), AcaoAfirmativa("X", PredicadoDnf.SemClausula)]));
        IReadOnlyList<FieldError> recusas = ExclusividadeEntreCotaEAcaoAfirmativa.RecusasDaExclusividadeEntreCotaEAcaoAfirmativa(configuracao);
        recusas.Select(r => (r.Field, r.Error.Code)).Should().Equal(
            ("distribuicaoVagas[0].modalidadeIds[3]", ProcessoSeletivoErrorCodes.CotaEAcaoAfirmativaDerivaveisJuntas),
            ("distribuicaoVagas[0].modalidadeIds[3]", ProcessoSeletivoErrorCodes.CotaEAcaoAfirmativaDerivaveisJuntas));
        recusas[0].Error.Message.Should().Contain("cota Z —");
        recusas[1].Error.Message.Should().Contain("cota A —");
        ApoioDasRecusasDeVagas.Painel(configuracao, "derivacao_cota_e_acao_afirmativa_juntas").Should().Be(recusas.Count == 0);
    }
}
