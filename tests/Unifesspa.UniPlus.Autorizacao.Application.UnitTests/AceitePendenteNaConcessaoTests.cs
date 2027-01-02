namespace Unifesspa.UniPlus.Autorizacao.Application.UnitTests;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Errors;
using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Autorizacao.Application.Queries.Concessoes;
using Unifesspa.UniPlus.Autorizacao.Domain.Errors;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Autorizacao.Domain.UnitTests.ApoioDoPedido;

public sealed class AceitePendenteNaConcessaoTests
{
    [Theory]
    [InlineData(ResultadoDoAcesso.Negado, ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente)]
    [InlineData(ResultadoDoAcesso.Permitido, ResultadoDoAcesso.Permitido)]
    [InlineData(ResultadoDoAcesso.Impedido, ResultadoDoAcesso.Impedido)]
    [InlineData(ResultadoDoAcesso.IdentidadeIncompleta, ResultadoDoAcesso.IdentidadeIncompleta)]
    public async Task Decidir_PermissoesAlternativas_RespeitaPrioridade(ResultadoDoAcesso alternativa, ResultadoDoAcesso esperado)
    {
        IVerificadorDeAcesso verificador = Substitute.For<IVerificadorDeAcesso>();
        int chamadas = 0;
        verificador.AvaliarAsync(default!, default, default).ReturnsForAnyArgs(chamada => Task.FromResult(
            DecisaoDeAcessoDeTeste.Tomada(chamadas++ == 0 ? ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente : alternativa,
                chamada.ArgAt<PermissionRequirement>(0))));

        (DecisaoPermitida? Permitida, bool ComEmail, ResultadoDoAcesso Resultado) acesso =
            await AcessoAConcessao.DecidirAsync(verificador, concessaoId: null, CancellationToken.None);

        acesso.Resultado.Should().Be(esperado);
        (acesso.Permitida is not null).Should().Be(esperado == ResultadoDoAcesso.Permitido);
        acesso.ComEmail.Should().BeFalse();
        await ConferirRecusasGravadasAsync(verificador, esperado == ResultadoDoAcesso.Permitido ? 0 : 1);
    }

    private static async Task ConferirRecusasGravadasAsync(IVerificadorDeAcesso verificador, int gravacoes)
    {
        await verificador.ReceivedWithAnyArgs(gravacoes).RegistrarDesfechoAsync(default!, default, default);
        await verificador.Received(gravacoes).RegistrarDesfechoAsync(
            Arg.Is<IReadOnlyCollection<DecisaoDeAcesso>>(static d => d.Count == 2), IntencaoDoRegistro.Pedido, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Obter_AceitePendente_DevolveErroCompartilhado()
    {
        ConcessaoComPerfil item = Item();
        IConcessaoRepository repositorio = Repositorio(item);
        Result<ConcessaoDto> resposta = await ObterConcessaoQueryHandler.Handle(new(item.Id), repositorio,
            VerificadorPendente(), new CenarioDaGovernancaDaVersao.RelogioFixo(Agora), CancellationToken.None);
        resposta.Error!.Code.Should().Be(ErrosDoAcesso.CodigoAceiteDoTermoDeConfidencialidadePendente);
    }

    [Theory]
    [InlineData(ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente, ErrosDoAcesso.CodigoAceiteDoTermoDeConfidencialidadePendente)]
    [InlineData(ResultadoDoAcesso.Negado, ConcessaoErrorCodes.NaoEncontrada)]
    public async Task Obter_ConcessaoInexistente_PreservaOMotivoDaRecusa(ResultadoDoAcesso resultado, string codigo)
    {
        IVerificadorDeAcesso verificador = Substitute.For<IVerificadorDeAcesso>();
        verificador.AvaliarAsync(default!, default, default).ReturnsForAnyArgs(chamada => Task.FromResult(
            DecisaoDeAcessoDeTeste.Tomada(resultado, chamada.ArgAt<PermissionRequirement>(0))));
        Result<ConcessaoDto> resposta = await ObterConcessaoQueryHandler.Handle(new(Guid.Empty),
            Substitute.For<IConcessaoRepository>(), verificador, new CenarioDaGovernancaDaVersao.RelogioFixo(Agora), CancellationToken.None);
        resposta.Error!.Code.Should().Be(codigo);
    }

    [Fact]
    public async Task Listar_AceitePendente_OmiteItensECursores()
    {
        ConcessaoComPerfil item = Item();
        ListarConcessoesQuery query = new(null, null, null, null, null, null, null, 20, PaginationDirection.Next);
        ListarConcessoesResult resposta = await ListarConcessoesQueryHandler.Handle(query, Repositorio(item),
            VerificadorPendente(), new CenarioDaGovernancaDaVersao.RelogioFixo(Agora), CancellationToken.None);
        resposta.Items.Should().BeEmpty();
        resposta.Anterior.Should().BeNull();
        resposta.Proximo.Should().BeNull();
    }

    private static ConcessaoComPerfil Item() =>
        new(ConcessaoBuilder.DoPerfil(PerfilComum(), Catalogo).Construir(), NomeDoPerfil.Reidratar("Perfil de teste"), 1);

    private static IConcessaoRepository Repositorio(ConcessaoComPerfil item)
    {
        IConcessaoRepository repositorio = Substitute.For<IConcessaoRepository>();
        repositorio.ObterComPerfilAsync(item.Id, default).Returns(item);
        repositorio.ListarPaginadoAsync(default!, default, default, default, default, default)
            .ReturnsForAnyArgs(([item], ("anterior", Guid.Empty), ("proximo", Guid.Empty)));
        return repositorio;
    }

    private static IVerificadorDeAcesso VerificadorPendente()
    {
        IVerificadorDeAcesso verificador = Substitute.For<IVerificadorDeAcesso>();
        verificador.AvaliarAsync(default!, default, default).ReturnsForAnyArgs(chamada => Task.FromResult(
            DecisaoDeAcessoDeTeste.Tomada(ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente, chamada.ArgAt<PermissionRequirement>(0))));
        return verificador;
    }

}
