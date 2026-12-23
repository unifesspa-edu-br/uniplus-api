namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.PreAnalise;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;

using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;

public sealed class ConferenciaDosPedidosTests
{
    private static readonly Guid Motivo = Guid.CreateVersion7();
    private static readonly ItemDoPedido Documento = new(Guid.CreateVersion7(), null, null);
    private static readonly ItemDoPedido Dado = new(null, "NOME_DA_MAE", null);

    private static readonly ItemQueAceitaPedido[] Itens =
    [
        new(Documento, "inscricao", PrazoEncerrado: false, AguardandoCorrecao: false),
        new(Dado, "inscricao", PrazoEncerrado: false, AguardandoCorrecao: false),
    ];

    [Fact]
    public void Conferir_DocumentoEDadoComMotivoESemTexto_Aceita()
    {
        Conferir(new(Documento, Motivo, null), new(Dado, Motivo, "  ")).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_SemMotivo_RecusaNoCampoDoMotivo()
    {
        FieldError recusa = Conferir(new PedidoInformado(Documento, null, "Arquivo ilegível.")).Should().ContainSingle().Which;

        (recusa.Field, recusa.Error.Code).Should().Be(("pedidos[0].motivoId", PreAnaliseErrorCodes.MotivoNaoInformado));
    }

    [Fact]
    public void Conferir_MotivoForaDosOferecidos_Recusa()
    {
        Conferir(new PedidoInformado(Documento, Guid.CreateVersion7(), null))
            .Should().ContainSingle().Which.Error.Code.Should().Be(PreAnaliseErrorCodes.MotivoNaoSeAplica);
    }

    [Theory]
    [InlineData(501, 'a')]
    [InlineData(1, '\u0007')]
    public void Conferir_ExplicacaoForaDoFormato_DaAMesmaRecusa(int quantos, char caractere)
    {
        Conferir(new PedidoInformado(Documento, Motivo, new string(caractere, quantos)))
            .Should().ContainSingle().Which.Error.Code.Should().Be(PedidoDeReenvioErrorCodes.TextoInvalido);
    }

    [Fact]
    public void Conferir_ItemEstranhoERepetido_RecusaCadaUmNaPosicaoDele()
    {
        IReadOnlyList<FieldError> recusas = Conferir(
            new(Documento, Motivo, null), new(Documento, Motivo, null), new(new(Guid.CreateVersion7(), null, null), Motivo, null));

        recusas.Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            ("pedidos[1]", PedidoDeReenvioErrorCodes.ItemRepetido), ("pedidos[2]", PedidoDeReenvioErrorCodes.ItemDesconhecido));
    }

    [Fact]
    public void Conferir_ItemAindaAguardandoCorrecao_Recusa()
    {
        ItemQueAceitaPedido[] itens = [new(Dado, "inscricao", PrazoEncerrado: false, AguardandoCorrecao: true)];

        ConferenciaDosPedidos.Conferir([new(Dado, Motivo, null)], itens, [Motivo])
            .Should().ContainSingle().Which.Error.Code.Should().Be(PedidoDeReenvioErrorCodes.JaRegistrado);
    }

    [Fact]
    public void Conferir_PrazoEncerrado_NaoERecusadoAqui()
    {
        ItemQueAceitaPedido[] itens = [new(Dado, "inscricao", PrazoEncerrado: true, AguardandoCorrecao: false)];

        ConferenciaDosPedidos.Conferir([new(Dado, Motivo, null)], itens, [Motivo]).Should().BeEmpty();
    }

    [Fact]
    public void ConferirParecer_SoComTexto_ExigeMotivo()
    {
        ConferenciaDosPedidos.ConferirParecer(new(null, "Falta a assinatura."), [Motivo])
            .Should().ContainSingle().Which.Field.Should().Be("parecerPreliminar.motivoId");
    }

    [Fact]
    public void ConferirParecer_SoComMotivoOuAusente_Aceita()
    {
        ConferenciaDosPedidos.ConferirParecer(new(Motivo, null), [Motivo]).Should().BeEmpty();
        ConferenciaDosPedidos.ConferirParecer(null, [Motivo]).Should().BeEmpty();
    }

    private static IReadOnlyList<FieldError> Conferir(params PedidoInformado[] pedidos) =>
        ConferenciaDosPedidos.Conferir(pedidos, Itens, [Motivo]);
}
