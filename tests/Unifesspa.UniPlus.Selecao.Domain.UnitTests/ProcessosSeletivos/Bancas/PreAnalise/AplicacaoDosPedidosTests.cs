namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.PreAnalise;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;

public sealed class AplicacaoDosPedidosTests
{
    private static readonly Guid Motivo = Guid.CreateVersion7();
    private static readonly ItemDoPedido Documento = new(Guid.CreateVersion7(), null, null);
    private static readonly ItemDoPedido Oculto = new(null, "RENDA", null);
    private static readonly ConteudoDoRascunho Vazio = new(Guid.CreateVersion7(), EscolhaDaListaId: null, []);

    [Fact]
    public void Aplicar_PedidoNovo_GuardaComOFormularioESemTextoEmBranco()
    {
        PedidosAplicados aplicados = Aplicar(Vazio, Pedir("  ")).Value!;

        aplicados.Mudou.Should().BeTrue();
        aplicados.Pedidos.Should().Equal(new PedidoDoRascunho(Documento, "inscricao", Motivo, null));
    }

    [Fact]
    public void Aplicar_RepeticaoDoSalvo_NaoMudaNada()
    {
        Aplicar(Salvo("Ilegível."), Pedir("Ilegível.")).Value!.Mudou.Should().BeFalse();
    }

    [Fact]
    public void Aplicar_Retirada_SaiDoRascunho()
    {
        PedidosAplicados aplicados = Aplicar(Salvo(null), new([], [Documento], TrocaParecer: false, Parecer: null)).Value!;

        aplicados.Mudou.Should().BeTrue();
        aplicados.Pedidos.Should().BeEmpty();
    }

    [Fact]
    public void Aplicar_ItemQueDeixouDeExistirSaiEOOcultoPermanece()
    {
        ConteudoDoRascunho salvo = Vazio with
        {
            Pedidos =
            [
                new(Oculto, "inscricao", Motivo, null),
                new(new(Guid.CreateVersion7(), null, null), "inscricao", Motivo, null),
            ],
        };

        Aplicar(salvo, Pedir(null)).Value!.Pedidos.Select(static pedido => pedido.Item).Should().Equal(Oculto, Documento);
    }

    [Fact]
    public void Aplicar_PrazoEncerrado_RecusaONovoEAceitaARepeticaoEARetirada()
    {
        Aplicar(Vazio, Pedir(null), prazoEncerrado: true)
            .Errors.Should().ContainSingle().Which.Error.Code.Should().Be(PreAnaliseErrorCodes.PrazoEncerrado);
        Aplicar(Salvo(null), Pedir(null), prazoEncerrado: true).IsSuccess.Should().BeTrue();
        Aplicar(Salvo(null), new([], [Documento], TrocaParecer: false, Parecer: null), prazoEncerrado: true)
            .IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Aplicar_MesmoItemPedidoERetirado_Recusa()
    {
        FieldError recusa = Aplicar(Vazio, Pedir(null) with { Retirados = [Documento] }).Errors.Should().ContainSingle().Which;

        (recusa.Field, recusa.Error.Code).Should().Be(("pedidosRetirados[0]", PedidoDeReenvioErrorCodes.ItemRepetido));
    }

    [Fact]
    public void Aplicar_ParecerPreliminar_AusenteMantemENuloRetira()
    {
        ConteudoDoRascunho salvo = Vazio with { ParecerPreliminar = new(Motivo, "Confira a renda.") };

        Aplicar(salvo, Pedir(null)).Value!.ParecerPreliminar.Should().Be(salvo.ParecerPreliminar);
        PedidosAplicados retirado = Aplicar(salvo, new([], [], TrocaParecer: true, Parecer: null)).Value!;
        (retirado.ParecerPreliminar, retirado.Mudou).Should().Be(((ParecerPreliminarDoRascunho?)null, true));
    }

    private static AlteracoesDaPreAnalise Pedir(string? explicacao) =>
        new([new(Documento, Motivo, explicacao)], [], TrocaParecer: false, Parecer: null);

    private static ConteudoDoRascunho Salvo(string? explicacao) =>
        Vazio with { Pedidos = [new(Documento, "inscricao", Motivo, explicacao)] };

    private static Result<PedidosAplicados> Aplicar(
        ConteudoDoRascunho salvo, AlteracoesDaPreAnalise alteracoes, bool prazoEncerrado = false) =>
        AplicacaoDosPedidos.Aplicar(salvo, alteracoes, new(
            [new(Documento, "inscricao", prazoEncerrado, AguardandoCorrecao: false)], [Oculto], [Motivo]));
}
