namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Manifestacao.PrazosDeTeste;

public sealed class PrazoDaManifestacaoDeInteresseTests
{
    [Fact(DisplayName = "O primeiro prazo guarda o processo, a versão, a fase, a chamada e o período, e não substitui outro")]
    public void Definir_GuardaChamadaEPeriodo()
    {
        PrazoDaManifestacaoDeInteresse prazo = Definir();

        prazo.ProcessoSeletivoId.Should().Be(ProcessoId);
        prazo.VersaoConfiguracaoId.Should().Be(VersaoId);
        prazo.FaseChave.Should().Be(FaseChave);
        prazo.NumeroDaChamada.Valor.Should().Be(2);
        prazo.Periodo.Should().Be(Periodo());
        prazo.SubstituiId.Should().BeNull();
    }

    [Fact(DisplayName = "O prazo guarda a conta que o definiu e o instante")]
    public void Definir_GuardaAutoria()
    {
        PrazoDaManifestacaoDeInteresse prazo = Definir();

        prazo.DefinidoPor.Should().Be(Conta);
        prazo.DefinidoEm.Should().Be(AntesDoInicio);
    }

    [Fact(DisplayName = "A alteração cria outro registro, com autoria própria, que aponta o substituído")]
    public void Alterar_CriaRegistroQueSubstitui()
    {
        PrazoDaManifestacaoDeInteresse atual = Definir();
        PrazoDaManifestacaoDeInteresse novo = Adiar(atual);

        novo.Id.Should().NotBe(atual.Id);
        novo.SubstituiId.Should().Be(atual.Id);
        novo.Fim.Should().Be(Fim.AddDays(3));
        novo.DefinidoPor.Should().Be("outra-conta");
        novo.DefinidoEm.Should().Be(Fim);
        atual.Fim.Should().Be(Fim);
    }

    [Fact(DisplayName = "A alteração conserva o processo, a chamada, a fase e a versão do primeiro prazo")]
    public void Alterar_ConservaProcessoChamadaFaseEVersao()
    {
        PrazoDaManifestacaoDeInteresse novo = Adiar(Adiar(Definir()), dias: 6);

        novo.ProcessoSeletivoId.Should().Be(ProcessoId);
        novo.VersaoConfiguracaoId.Should().Be(VersaoId);
        novo.FaseChave.Should().Be(FaseChave);
        novo.NumeroDaChamada.Valor.Should().Be(2);
    }

    [Fact(DisplayName = "O mesmo período não cria registro, nem informado em outro fuso")]
    public void Alterar_MesmoPeriodo_NaoCriaRegistro() =>
        Definir().Alterar(Periodo(Inicio.ToUniversalTime(), Fim), Conta, Inicio).Should().BeNull();

    private static PrazoDaManifestacaoDeInteresse Definir() =>
        PrazoDaManifestacaoDeInteresse.Definir(ProcessoId, VersaoId, FaseChave, Conferido(2, Inicio, Fim), Conta, AntesDoInicio);

    private static PrazoDaManifestacaoDeInteresse Adiar(PrazoDaManifestacaoDeInteresse prazo, int dias = 3) =>
        prazo.Alterar(Periodo(Inicio, Fim.AddDays(dias)), "outra-conta", Fim)!;
}
