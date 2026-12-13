namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

public sealed class FaixaDeIntegrantesTests
{
    [Fact]
    public void Criar_AtoIndividualSemVotacao_AceitaFaixaEVice()
    {
        var declarada = new DeclaracaoDaDeliberacao(ModoDeDeliberacao.AtoIndividual.Codigo(), null, 0,
            new(null, null, null, null, null), new(1, 100), true);

        Result<RegraDeDeliberacao> resultado = RegraDeDeliberacao.Criar(declarada);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Integrantes.Should().BeNull();
        resultado.Value.FaixaDeIntegrantes.Should().Be(new FaixaDeIntegrantes(1, 100));
        resultado.Value.TemVicePresidente.Should().BeTrue();
    }

    [Fact]
    public void Criar_FaixaInvertidaComExatoEVotacao_AcumulaRecusasNaOrdem()
    {
        var declarada = new DeclaracaoDaDeliberacao(ModoDeDeliberacao.ColegiadaComVotacao.Codigo(), 3, 0,
            new(2, CriterioDeVotacao.MaioriaSimples.Codigo(), DesempateDaVotacao.VotoDaPresidencia.Codigo(),
                EncerramentoDaVotacao.PresidenciaNoQuorum.Codigo(), null), new(4, 2));

        Result<RegraDeDeliberacao> resultado = RegraDeDeliberacao.Criar(declarada);

        resultado.Errors.Select(e => (e.Error.Code, e.Error.Message)).Should().Equal(
            ("Banca.FaixaDeIntegrantesInvalida", "Informe limites positivos, com o mínimo menor ou igual ao máximo."),
            ("Banca.IntegrantesExatosComFaixa", "Declare o número exato de titulares ou a faixa de integrantes."),
            ("Banca.FaixaExigeAtoIndividualSemVotacao", "A faixa só é aceita em ato individual sem votação, inclusive no recurso."));
    }
}
