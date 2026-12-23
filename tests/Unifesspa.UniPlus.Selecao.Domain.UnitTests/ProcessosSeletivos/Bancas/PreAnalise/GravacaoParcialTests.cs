namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.PreAnalise;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;

public sealed class GravacaoParcialTests
{
    private static readonly Guid Motivo = Guid.CreateVersion7();
    private static readonly ItemDoPedido Documento = new(Guid.CreateVersion7(), null, null);
    private static readonly ConteudoDoRascunho Vazio = new(Guid.CreateVersion7(), EscolhaDaListaId: null, []);
    private static readonly AlteracoesDaPreAnalise Pedir = new([new(Documento, Motivo, null)], [], TrocaParecer: false, Parecer: null);

    private static readonly ContextoDosPedidos Contexto = new(
        [new(Documento, "inscricao", PrazoEncerrado: false, AguardandoCorrecao: false)], [], [Motivo]);

    [Fact]
    public void Aplicar_SoPedidos_NaoExigeMarcacao()
    {
        Result<MudancaNoRascunho> mudanca = GravacaoParcial.Aplicar(Vazio, Pedir, Contexto, marcacoesInformadas: 0, NaoMarcar);

        mudanca.Value!.Mudou.Should().BeTrue();
        mudanca.Value!.Conteudo.Pedidos.Should().ContainSingle();
    }

    [Fact]
    public void Aplicar_PedidoNaBancaDeAnalise_Recusa()
    {
        GravacaoParcial.Aplicar(Vazio, Pedir, contexto: null, marcacoesInformadas: 0, NaoMarcar)
            .Errors.Should().ContainSingle().Which.Error.Code.Should().Be(ConferenciaDaBancaErrorCodes.SomenteNaPreAnalise);
    }

    [Fact]
    public void Aplicar_MarcacaoEPedidoRecusados_ApontaOsDois()
    {
        AlteracoesDaPreAnalise semMotivo = new([new(Documento, null, null)], [], TrocaParecer: false, Parecer: null);

        Result<MudancaNoRascunho> mudanca = GravacaoParcial.Aplicar(Vazio, semMotivo, Contexto, marcacoesInformadas: 1,
            static () => Result<MudancaNoRascunho>.ValidationFailure(
                [new FieldError("marcacoes[0].resposta", ConferenciaDaBancaErrors.RespostaInvalida())]));

        mudanca.Errors.Select(static erro => erro.Field).Should().Equal("marcacoes[0].resposta", "pedidos[0].motivoId");
    }

    [Fact]
    public void Aplicar_SemNadaDaPreAnalise_ValemSoAsMarcacoes()
    {
        Result<MudancaNoRascunho> marcadas = Result<MudancaNoRascunho>.Success(new(Vazio, Mudou: true));

        GravacaoParcial.Aplicar(Vazio, AlteracoesDaPreAnalise.Nenhuma, contexto: null, marcacoesInformadas: 1, () => marcadas)
            .Should().BeSameAs(marcadas);
    }

    [Fact]
    public void Aplicar_ListaVaziaNaBancaDeAnalise_Recusa()
    {
        AlteracoesDaPreAnalise listaVazia = AlteracoesDaPreAnalise.Nenhuma with { ListasInformadas = true };

        GravacaoParcial.Aplicar(Vazio, listaVazia, contexto: null, marcacoesInformadas: 0, NaoMarcar)
            .Errors.Should().ContainSingle().Which.Error.Code.Should().Be(ConferenciaDaBancaErrorCodes.SomenteNaPreAnalise);
    }

    private static Result<MudancaNoRascunho> NaoMarcar() => throw new InvalidOperationException("Não há marcação a aplicar.");
}
