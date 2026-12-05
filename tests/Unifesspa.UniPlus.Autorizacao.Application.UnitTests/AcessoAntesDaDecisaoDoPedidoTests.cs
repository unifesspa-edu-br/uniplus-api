namespace Unifesspa.UniPlus.Autorizacao.Application.UnitTests;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Errors;
using Unifesspa.UniPlus.Autorizacao.Application.Commands.Pedidos;
using Unifesspa.UniPlus.Autorizacao.Application.Commands.RevisoesDasConcessoes;
using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Errors;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class AcessoAntesDaDecisaoDoPedidoTests
{
    [Theory]
    [InlineData(true, true, ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente, ErrosDoAcesso.CodigoAceiteDoTermoDeConfidencialidadePendente)]
    [InlineData(true, false, ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente, ErrosDoAcesso.CodigoAceiteDoTermoDeConfidencialidadePendente)]
    [InlineData(false, true, ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente, ErrosDoAcesso.CodigoAceiteDoTermoDeConfidencialidadePendente)]
    [InlineData(false, false, ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente, ErrosDoAcesso.CodigoAceiteDoTermoDeConfidencialidadePendente)]
    [InlineData(true, true, ResultadoDoAcesso.Negado, PedidoErrorCodes.SemPermissao)]
    [InlineData(true, false, ResultadoDoAcesso.Negado, PedidoErrorCodes.SemPermissao)]
    [InlineData(false, true, ResultadoDoAcesso.Negado, PedidoErrorCodes.SemPermissao)]
    [InlineData(false, false, ResultadoDoAcesso.Negado, PedidoErrorCodes.SemPermissao)]
    public async Task Decidir_SemAcesso_ConsultaSomenteExistencia(bool aprovar, bool existe, ResultadoDoAcesso resultado, string codigo)
    {
        Cenario cenario = new(resultado, existe);
        Result<PedidoDeConcessaoDto> resposta = await cenario.DecidirAsync(aprovar);

        resposta.Error!.Code.Should().Be(codigo);
        await cenario.Pedidos.Received(1).ExisteAsync(cenario.PedidoId, Arg.Any<CancellationToken>());
        cenario.Pedidos.ReceivedCalls().Should().ContainSingle();
        await cenario.Papel.DidNotReceive().TravarAsync(Arg.Any<CancellationToken>());
        cenario.Decisoes.Should().NotBeEmpty().And.OnlyContain(d => d.Registro.ResourceId == (existe ? cenario.PedidoId : null));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Decidir_ComAcessoEPedidoInexistente_RetornaNaoEncontrado(bool aprovar)
    {
        Cenario cenario = new(ResultadoDoAcesso.Permitido, false);
        Result<PedidoDeConcessaoDto> resposta = await cenario.DecidirAsync(aprovar);

        resposta.Error!.Code.Should().Be(PedidoErrorCodes.NaoEncontrado);
        await cenario.Pedidos.Received().ObterPerfilIdAsync(cenario.PedidoId, Arg.Any<CancellationToken>());
        await cenario.Pedidos.DidNotReceive().ExisteAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    private sealed class Cenario
    {
        private readonly IConcessaoRepository _concessoes = Substitute.For<IConcessaoRepository>();
        private readonly CatalogoDaAplicacao _catalogo = new([]);
        private readonly TimeProvider _relogio = new CenarioDaGovernancaDaVersao.RelogioFixo(DateTimeOffset.UnixEpoch);
        public Guid PedidoId { get; } = Guid.NewGuid();
        public IPedidoDeConcessaoRepository Pedidos { get; } = Substitute.For<IPedidoDeConcessaoRepository>();
        public IPapelDoRepresentante Papel { get; } = Substitute.For<IPapelDoRepresentante>();
        public IVerificadorDeAcesso Verificador { get; } = Substitute.For<IVerificadorDeAcesso>();
        public List<DecisaoNegada> Decisoes { get; } = [];

        public Cenario(ResultadoDoAcesso resultado, bool existe)
        {
            Pedidos.ExisteAsync(PedidoId, Arg.Any<CancellationToken>()).Returns(existe);
            Pedidos.ObterPerfilIdAsync(PedidoId, Arg.Any<CancellationToken>())
                .Returns(resultado == ResultadoDoAcesso.Permitido ? (Guid?)null : PerfisDeSistema.RepresentanteDoControladorId);
            Verificador.AvaliarAsync(default!, default, default).ReturnsForAnyArgs(chamada => Task.FromResult(
                DecisaoDeAcessoDeTeste.Tomada(resultado, chamada.ArgAt<PermissionRequirement>(0), chamada.ArgAt<ResourceContext?>(1))));
            _ = Verificador.RegistrarDesfechoAsync(Arg.Do<IReadOnlyCollection<DecisaoDeAcesso>>(
                decisoes => Decisoes.AddRange(decisoes.OfType<DecisaoNegada>())), Arg.Any<IntencaoDoRegistro>(), Arg.Any<CancellationToken>());
            Pedidos.ClearReceivedCalls();
            Verificador.ClearReceivedCalls();
        }

        public async Task<Result<PedidoDeConcessaoDto>> DecidirAsync(bool aprovar)
        {
            GravacaoDaDecisaoDoPedido gravacao = ApoioDaRecusa.Gravacao(new DoublesDaInstalacao.UnidadeDeTrabalho());
            MaterializacaoPrevia previa = new(Substitute.For<IRevisaoDasConcessoesRepository>(), Substitute.For<IServiceScopeFactory>(), _relogio);
            if (aprovar)
            {
                AprovacaoDoPedido servico = new(Pedidos, _concessoes, _catalogo, Papel, previa, gravacao, _relogio);
                return (await servico.AprovarAsync(new(PedidoId), Verificador, DoublesDaInstalacao.Executor, default)).Resposta;
            }

            RecusaDoPedido recusa = new(Pedidos, _concessoes, _catalogo, gravacao, _relogio);
            return (await recusa.RecusarAsync(new(PedidoId, "Motivo"), Verificador, DoublesDaInstalacao.Executor, default)).Resposta;
        }
    }
}
