namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed class ConfirmacaoDoEmailDaBancaTests
{
    private static readonly DateTimeOffset Envio = new(2027, 1, 29, 13, 0, 0, TimeSpan.Zero);
    private static readonly byte[] Certo = [1, 2, 3];
    private static readonly byte[] Errado = [3, 2, 1];

    [Fact(DisplayName = "O código certo confirma o endereço e apaga o resumo")]
    public void Conferir_CodigoCerto_Confirma()
    {
        ConfirmacaoDoEmailDaBanca confirmacao = Pedida();

        confirmacao.Conferir(Certo, Envio.AddMinutes(1)).Should().Be(SituacaoDoCodigoDigitado.Confirmado);

        confirmacao.ConfirmadoEm.Should().Be(Envio.AddMinutes(1));
        confirmacao.CodigoResumo.Should().BeNull();
    }

    [Fact(DisplayName = "Confirmar de novo o que já foi confirmado responde confirmado, mesmo depois de vencido")]
    public void Conferir_JaConfirmado_ContinuaConfirmado()
    {
        ConfirmacaoDoEmailDaBanca confirmacao = Pedida();
        confirmacao.Conferir(Certo, Envio);

        confirmacao.Conferir(Errado, Envio.AddDays(1)).Should().Be(SituacaoDoCodigoDigitado.Confirmado);

        confirmacao.ConfirmadoEm.Should().Be(Envio);
    }

    [Fact(DisplayName = "O código errado gasta uma tentativa; a última apaga o resumo e nem o certo confirma depois")]
    public void Conferir_CodigoErrado_EsgotaAsTentativas()
    {
        ConfirmacaoDoEmailDaBanca confirmacao = Pedida(tentativas: 2);

        confirmacao.Conferir(Errado, Envio).Should().Be(SituacaoDoCodigoDigitado.Incorreto);
        confirmacao.TentativasRestantes.Should().Be(1);
        confirmacao.Conferir(Errado, Envio).Should().Be(SituacaoDoCodigoDigitado.TentativasEsgotadas);
        confirmacao.Conferir(Certo, Envio).Should().Be(SituacaoDoCodigoDigitado.TentativasEsgotadas);

        confirmacao.ConfirmadoEm.Should().BeNull();
        confirmacao.CodigoResumo.Should().BeNull();
    }

    [Fact(DisplayName = "O pedido substituído perde o resumo, e o que já confirmou continua confirmado")]
    public void Substituir_ApagaOResumo()
    {
        ConfirmacaoDoEmailDaBanca pendente = Pedida();
        ConfirmacaoDoEmailDaBanca confirmada = Pedida();
        confirmada.Conferir(Certo, Envio);

        pendente.Substituir();
        confirmada.Substituir();

        pendente.CodigoResumo.Should().BeNull();
        confirmada.ConfirmadoEm.Should().Be(Envio);
    }

    [Fact(DisplayName = "O código vencido não confirma nem gasta tentativa")]
    public void Conferir_Vencido_NaoGastaTentativa()
    {
        ConfirmacaoDoEmailDaBanca confirmacao = Pedida();

        confirmacao.Conferir(Certo, Envio.AddMinutes(15)).Should().Be(SituacaoDoCodigoDigitado.Vencido);

        confirmacao.TentativasRestantes.Should().Be(5);
        confirmacao.ConfirmadoEm.Should().BeNull();
    }

    [Theory(DisplayName = "O endereço se compara sem diferença entre maiúsculas e minúsculas e sem espaços nas pontas")]
    [InlineData("helena.teste@gmail.com", true)]
    [InlineData("  Helena.Teste@GMAIL.com ", true)]
    [InlineData("helena.outra@gmail.com", false)]
    public void EhDoEndereco_ComparaSemCaixaNemEspacos(string endereco, bool mesmo) =>
        Pedida().EhDoEndereco(endereco).Should().Be(mesmo);

    private static ConfirmacaoDoEmailDaBanca Pedida(int tentativas = 5) => ConfirmacaoDoEmailDaBanca.Pedir(
        Guid.CreateVersion7(),
        new PedidoDeCodigoDoEmail(Guid.CreateVersion7(), Guid.CreateVersion7(), 1, " helena.teste@gmail.com ", Guid.CreateVersion7()),
        Certo,
        new ValidadeDoCodigoDoEmail(Envio, TimeSpan.FromMinutes(15), tentativas));
}
