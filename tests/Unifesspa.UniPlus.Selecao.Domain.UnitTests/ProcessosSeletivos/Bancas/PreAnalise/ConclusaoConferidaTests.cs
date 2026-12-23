namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.PreAnalise;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;

public sealed class ConclusaoConferidaTests
{
    private const string Legivel = "arquivo_legivel";

    private static readonly Guid Motivo = Guid.CreateVersion7();
    private static readonly ItemDoPedido Documento = new(Guid.CreateVersion7(), null, null);
    private static readonly ItemDoPedido Dado = new(null, "NOME_DA_MAE", null);

    [Fact]
    public void Conferir_PrazoEncerradoNumDosFormularios_SeparaOPedidoQueNaoChegaAPessoa()
    {
        ConclusaoConferida conferida = Conferir(
            new([new(Legivel, "ATENDIDO")], [new(Documento, Motivo, null), new(Dado, Motivo, "  ")], new(Motivo, null)),
            Contexto(dadoComPrazoEncerrado: true)).Value!;

        conferida.Pedidos.Select(static pedido => pedido.Item).Should().Equal(Documento);
        conferida.NaoEntregues.Select(static pedido => (pedido.Item, pedido.Explicacao)).Should().Equal((Dado, null));
        conferida.ParecerPreliminar!.MotivoId.Should().Be(Motivo);
    }

    [Fact]
    public void Conferir_SemMarcacaoESemMotivo_DevolveAsDuasRecusas()
    {
        Result<ConclusaoConferida> recusada = Conferir(new([], [new(Documento, null, null)], null), Contexto());

        recusada.Errors.Select(static recusa => recusa.Field).Should().Contain("pedidos[0].motivoId").And.HaveCount(2);
    }

    [Fact]
    public void Conferir_PedidosNaoInformados_RecusaJuntoDasDemais()
    {
        Result<ConclusaoConferida> recusada = Conferir(new([], null, new(null, null)), Contexto());

        recusada.Errors.Should().HaveCount(3);
        recusada.Errors[1].Field.Should().Be("pedidos");
        recusada.Errors[1].Error.Code.Should().Be(CodigosDeValidacao.Obrigatorio);
    }

    [Fact]
    public void Conferir_ListaDePedidosVazia_Aceita() =>
        Conferir(new([new(Legivel, "ATENDIDO")], [], null), Contexto()).IsSuccess.Should().BeTrue();

    [Fact]
    public void Conferir_ItemQueQuemAvaliaNaoAbre_Recusa()
    {
        ContextoDosPedidos contexto = Contexto() with { Ocultos = [Dado] };

        Result<ConclusaoConferida> recusada = Conferir(new([new(Legivel, "ATENDIDO")], [], null), contexto);

        recusada.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(ParecerDaBancaErrorCodes.ItemSemAcesso);
    }

    [Fact]
    public void ComOsPrazosDe_UmFormularioEncerraDepois_SoOPedidoDeleDeixaDeSerEntregue()
    {
        ConclusaoConferida conferida = DoisPedidos(dadoComPrazoEncerrado: false);

        ConclusaoConferida vigente = conferida.ComOsPrazosDe(new HashSet<string> { "HABILITACAO" }).Value!;

        vigente.Pedidos.Select(static pedido => pedido.Item).Should().Equal(Documento);
        vigente.NaoEntregues.Select(static pedido => pedido.Item).Should().Equal(Dado);
    }

    [Fact]
    public void ComOsPrazosDe_FormularioEncerradoReabre_Recusa()
    {
        ConclusaoConferida conferida = DoisPedidos(dadoComPrazoEncerrado: true);

        Result<ConclusaoConferida> recusada = conferida.ComOsPrazosDe(new HashSet<string> { "HABILITACAO", "INSCRICAO" });

        recusada.Error!.Code.Should().Be(AvaliacaoDaConvocacaoErrorCodes.PrecondicaoFalhou);
    }

    private static ConclusaoConferida DoisPedidos(bool dadoComPrazoEncerrado) => Conferir(
        new([new(Legivel, "ATENDIDO")], [new(Documento, Motivo, null), new(Dado, Motivo, null)], null),
        Contexto(dadoComPrazoEncerrado)).Value!;

    private static ContextoDosPedidos Contexto(bool dadoComPrazoEncerrado = false) => new(
        [new(Documento, "HABILITACAO", PrazoEncerrado: false, AguardandoCorrecao: false),
            new(Dado, "INSCRICAO", dadoComPrazoEncerrado, AguardandoCorrecao: false)],
        [], [Motivo]);

    private static Result<ConclusaoConferida> Conferir(ConclusaoInformada informada, ContextoDosPedidos contexto) =>
        ConclusaoConferida.Conferir(informada, [Legivel], contexto);
}
