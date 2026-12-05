namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ModalidadesComoDadoDasRegrasTests
{
    [Fact]
    public void ComoDadoDasRegras_SemDerivacao_NaoInformado() =>
        ModalidadesDeConcorrencia.SemDerivacao.ComoDadoDasRegras().Estado.Should().Be(EstadoDado.NaoInformado);

    [Fact]
    public void ComoDadoDasRegras_FaltaResponder_Indeterminado() =>
        Modalidades(SituacaoDasModalidades.FaltaResponder).ComoDadoDasRegras().Estado.Should().Be(EstadoDado.Indeterminado);

    [Fact]
    public void ComoDadoDasRegras_NaoConcorre_ListaVazia()
    {
        DadoResolvido dado = Modalidades(SituacaoDasModalidades.NaoConcorre).ComoDadoDasRegras();
        dado.Estado.Should().Be(EstadoDado.Resolvido);
        RespostaDeCampo.Codigos(dado.Valor!.Value).Should().BeEmpty();
    }

    [Fact]
    public void ComoDadoDasRegras_Concorre_ListaOsCodigos()
    {
        ModalidadesDeConcorrencia modalidades = new(SituacaoDasModalidades.Concorre, [new("AC", "Ampla concorrência", 0)], [], new([], []));
        RespostaDeCampo.Codigos(modalidades.ComoDadoDasRegras().Valor!.Value).Should().Equal("AC");
    }

    private static ModalidadesDeConcorrencia Modalidades(SituacaoDasModalidades situacao) => new(situacao, [], [], new([], []));
}
