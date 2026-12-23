namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class PedidoDeApontamentoTests
{
    private static readonly Guid Inscricao = Guid.CreateVersion7();
    private static readonly Guid Curso = Guid.CreateVersion7();

    [Fact(DisplayName = "Sem inscrição nem curso o pedido é do cálculo inteiro; com os dois, da pessoa no curso")]
    public void Pessoa_AlvoCompleto_DizDeQuemEOErro()
    {
        PedidoDeApontamento doCalculo = new(null, null, "erro");
        PedidoDeApontamento daPessoa = new(Inscricao, Curso, "erro");

        (doCalculo.Pessoa, doCalculo.AlvoIncompleto).Should().Be((null, false));
        (daPessoa.Pessoa, daPessoa.AlvoIncompleto).Should().Be((new PessoaNoCurso(Inscricao, Curso), false));
        daPessoa.RecusasDaDeclaracao().Should().BeEmpty();
    }

    [Theory(DisplayName = "O texto é obrigatório e tem até 500 caracteres")]
    [InlineData(null, 0, false)]
    [InlineData("   ", 0, false)]
    [InlineData(null, 500, true)]
    [InlineData(null, 501, false)]
    public void RecusasDaDeclaracao_Texto_ConfereOTamanho(string? texto, int repeticoes, bool aceito)
    {
        string? informado = repeticoes == 0 ? texto : new string('a', repeticoes);
        PedidoDeApontamento pedido = new(null, null, informado);

        pedido.TextoValido.Should().Be(aceito);
        pedido.RecusasDaDeclaracao().Select(static r => (r.Field, r.Error.Code)).Should().Equal(
            aceito ? [] : [("textoDoErro", ApontamentoDaClassificacaoErrorCodes.TextoInvalido)]);
    }

    [Theory(DisplayName = "Inscrição sem curso, ou curso sem inscrição, é recusado no campo que faltou, junto com o texto inválido")]
    [InlineData(true, "ofertaCursoOrigemId")]
    [InlineData(false, "inscricaoId")]
    public void RecusasDaDeclaracao_AlvoIncompleto_JuntaAsRecusas(bool soAInscricao, string campo)
    {
        PedidoDeApontamento pedido = new(soAInscricao ? Inscricao : null, soAInscricao ? null : Curso, "");

        pedido.Pessoa.Should().BeNull();
        pedido.RecusasDaDeclaracao().Select(static r => (r.Field, r.Error.Code)).Should().Equal(
            ("textoDoErro", ApontamentoDaClassificacaoErrorCodes.TextoInvalido),
            (campo, ApontamentoDaClassificacaoErrorCodes.AlvoIncompleto));
    }

    [Fact(DisplayName = "O texto não aparece na representação em texto nem nas recusas")]
    public void ToString_ComTexto_NaoOMostra()
    {
        string texto = new('x', 501);
        PedidoDeApontamento pedido = new(Inscricao, null, texto);

        pedido.ToString().Should().NotContain("xxx");
        pedido.RecusasDaDeclaracao().Should().OnlyContain(static r => !r.Error.Message.Contains("xxx", StringComparison.Ordinal));
    }
}
