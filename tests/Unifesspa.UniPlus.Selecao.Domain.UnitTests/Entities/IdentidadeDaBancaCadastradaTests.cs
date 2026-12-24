namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed class IdentidadeDaBancaCadastradaTests
{
    [Theory(DisplayName = "A banca cadastrada fica no processo e no lugar da origem, com identificador e chave próprios")]
    [InlineData(LugarDaBanca.Fase)]
    [InlineData(LugarDaBanca.Etapa)]
    public void CadastrarAoLadoDe_BancaDoEdital_CriaAOutraNoMesmoLugar(LugarDaBanca lugar)
    {
        IdentidadeDaBanca origem = IdentidadesDasBancasDeTeste.Declarada(lugar: lugar);

        IdentidadeDaBanca cadastrada = IdentidadeDaBanca.CadastrarAoLadoDe(origem);

        (cadastrada.ProcessoSeletivoId, cadastrada.Lugar, cadastrada.BancaDeOrigemId).Should().Be((origem.ProcessoSeletivoId, lugar, origem.Id));
        cadastrada.Id.Should().NotBe(origem.Id).And.NotBeEmpty();
        cadastrada.Chave.Valor.Should().Be($"cadastrada_{cadastrada.Id:N}");
        cadastrada.EhCadastradaPelaUnidade().Should().BeTrue();
        origem.EhCadastradaPelaUnidade().Should().BeFalse();
    }

    [Fact(DisplayName = "Duas bancas ao lado da mesma origem não repetem o identificador nem a chave")]
    public void CadastrarAoLadoDe_DuasVezes_NaoRepete()
    {
        IdentidadeDaBanca origem = IdentidadesDasBancasDeTeste.Declarada();
        IdentidadeDaBanca primeira = IdentidadeDaBanca.CadastrarAoLadoDe(origem);
        IdentidadeDaBanca segunda = IdentidadeDaBanca.CadastrarAoLadoDe(origem);

        segunda.Id.Should().NotBe(primeira.Id);
        segunda.Chave.Should().NotBe(primeira.Chave);
    }

    [Fact(DisplayName = "A origem é sempre uma banca que o edital declara e não retirou")]
    public void CadastrarAoLadoDe_OrigemQueNaoServe_Lanca()
    {
        IdentidadeDaBanca retirada = IdentidadesDasBancasDeTeste.Declarada();
        retirada.RetirarNaVersao(2);
        IdentidadeDaBanca cadastrada = IdentidadeDaBanca.CadastrarAoLadoDe(IdentidadesDasBancasDeTeste.Declarada());
        IdentidadeDaBanca semProcesso = IdentidadesDasBancasDeTeste.Declarada(processo: Guid.Empty);

        foreach (IdentidadeDaBanca origem in new[] { retirada, cadastrada, semProcesso })
        {
            FluentActions.Invoking(() => IdentidadeDaBanca.CadastrarAoLadoDe(origem)).Should().Throw<ArgumentException>().WithParameterName("origem");
        }
    }
}
