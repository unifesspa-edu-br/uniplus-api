namespace Unifesspa.UniPlus.Autorizacao.Application.UnitTests;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Errors;
using Unifesspa.UniPlus.Autorizacao.Application.Commands.Pedidos;
using Unifesspa.UniPlus.Autorizacao.Application.Queries.Pedidos;
using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.Domain.Errors;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Autorizacao.Application.UnitTests.DoublesDaInstalacao;

public sealed class RecusaNasPortasDoPedidoTests
{
    [Theory]
    [InlineData(ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente, ErrosDoAcesso.CodigoAceiteDoTermoDeConfidencialidadePendente)]
    [InlineData(ResultadoDoAcesso.Negado, PedidoErrorCodes.NaoEncontrado)]
    public async Task Obter_QuemNaoEParteSemAcesso_PreservaOMotivoDaRecusa(ResultadoDoAcesso resultado, string codigo)
    {
        Cenario cenario = new(resultado);
        Result<PedidoDeConcessao> resposta = await VisibilidadeDoPedido.ObterAsync(cenario.Pedido.Id, cenario.Leitor,
            cenario.Repositorio, cenario.Verificador, CancellationToken.None);
        resposta.Error!.Code.Should().Be(codigo);
    }

    [Theory]
    [InlineData(ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente, ErrosDoAcesso.CodigoAceiteDoTermoDeConfidencialidadePendente)]
    [InlineData(ResultadoDoAcesso.Negado, PedidoErrorCodes.NaoEncontrado)]
    public async Task Obter_PedidoInexistente_PreservaOMotivoDaRecusa(ResultadoDoAcesso resultado, string codigo)
    {
        Cenario cenario = new(resultado);
        cenario.Repositorio.ObterParaLeituraAsync(default, default).ReturnsForAnyArgs((PedidoDeConcessao?)null);
        Result<PedidoDeConcessao> resposta = await VisibilidadeDoPedido.ObterAsync(Guid.Empty, cenario.Leitor,
            cenario.Repositorio, cenario.Verificador, CancellationToken.None);
        resposta.Error!.Code.Should().Be(codigo);
    }

    [Theory]
    [InlineData(ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente, ErrosDoAcesso.CodigoAceiteDoTermoDeConfidencialidadePendente)]
    [InlineData(ResultadoDoAcesso.Negado, PedidoErrorCodes.SemPermissao)]
    public async Task Listar_FilaSemAcesso_PreservaOMotivoDaRecusa(ResultadoDoAcesso resultado, string codigo)
    {
        Cenario cenario = new(resultado);
        Result<ListarPedidosDeConcessaoResult> resposta = await ListarPedidosDeConcessaoQueryHandler.Handle(
            new(FilaDePedidos.Todos, null, null, null, 10, PaginationDirection.Next), cenario.Repositorio,
            cenario.Verificador, cenario.Usuario, CancellationToken.None);
        resposta.Error!.Code.Should().Be(codigo);
    }

    private sealed class Cenario
    {
        public Cenario(ResultadoDoAcesso resultado)
        {
            Verificador.AvaliarAsync(default!, default, default).ReturnsForAnyArgs(chamada => Task.FromResult(
                DecisaoDeAcessoDeTeste.Tomada(resultado, chamada.ArgAt<PermissionRequirement>(0))));
            Usuario.Issuer.Returns("emissor");
            Usuario.UserId.Returns("leitor");
            Repositorio.ObterParaLeituraAsync(default, default).ReturnsForAnyArgs(Pedido);
        }

        public PessoaNoToken Leitor { get; } = new(new Identidade("emissor", "leitor"), null, null, false);
        public PedidoDeConcessao Pedido { get; } = CriarPedido();
        public IPedidoDeConcessaoRepository Repositorio { get; } = Substitute.For<IPedidoDeConcessaoRepository>();
        public IVerificadorDeAcesso Verificador { get; } = Substitute.For<IVerificadorDeAcesso>();
        public IUserContext Usuario { get; } = Substitute.For<IUserContext>();

        private static PedidoDeConcessao CriarPedido() => CriacaoDoPedido.Criar(
            new PartesDoPedido(new PessoaNoToken(new Identidade("emissor", "solicitante"), "Solicitante", "conta@uniplus-test.local", true), null),
            PerfisDeTeste.Vigente("Perfil", "Descrição", ["geral:pedidos:consultar"], new CatalogoInstitucional()),
            EscopoDaConcessao.DaInstituicao(), new DeclaracaoDoPedido("Justificativa para o pedido."),
            new DominiosDeTeste(), new CatalogoInstitucional(), DateTimeOffset.UnixEpoch).Value!;
    }
}
