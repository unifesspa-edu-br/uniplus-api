namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados.ApoioDasModalidadesOfertadas;

public sealed class RecusasDoRemanejamentoIncoerenteComANaturezaTests
{
    [Fact]
    public void ModalidadesRepetidasEmCursos_DevolveUmaRecusaPorCodigoNaPrimeiraOcorrencia()
    {
        ModalidadeSelecionada acaoZ = ApoioDasRecusasDeVagas.SemRemanejamento("Z");
        ModalidadeSelecionada acaoA = ApoioDasRecusasDeVagas.SemRemanejamento("A");
        ConfiguracaoDeclarada configuracao = ApoioDasRecusasDeVagas.Configuracao(ApoioDasRecusasDeVagas.Ofertas([Ampla(), acaoZ, acaoA], [Ampla(), acaoZ]));
        IReadOnlyList<FieldError> recusas = RegrasDasModalidadesNasOfertas.RemanejamentoIncoerenteComANatureza(configuracao.Vagas.DistribuicaoVagas);
        recusas.Select(r => (r.Field, r.Error.Code)).Should().Equal(
            ("distribuicaoVagas[0].modalidadeIds[1]", ProcessoSeletivoErrorCodes.RemanejamentoIncoerenteComANatureza),
            ("distribuicaoVagas[0].modalidadeIds[2]", ProcessoSeletivoErrorCodes.RemanejamentoIncoerenteComANatureza));
        ApoioConformidadePublicabilidadeEstrutural.Painel(configuracao, "modalidade_remanejamento_incoerente_com_a_natureza").Should().Be(recusas.Count == 0);
    }
}
