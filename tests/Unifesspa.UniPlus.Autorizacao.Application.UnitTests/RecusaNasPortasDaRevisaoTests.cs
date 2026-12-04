namespace Unifesspa.UniPlus.Autorizacao.Application.UnitTests;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Errors;
using Unifesspa.UniPlus.Autorizacao.Application.Commands.Revisoes;
using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Autorizacao.Application.Queries.Revisoes;
using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Errors;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class RecusaNasPortasDaRevisaoTests
{
    [Theory]
    [InlineData(ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente, ErrosDoAcesso.CodigoAceiteDoTermoDeConfidencialidadePendente)]
    [InlineData(ResultadoDoAcesso.Negado, RevisaoErrorCodes.SemPermissao)]
    public async Task Listar_SemAcesso_PreservaOMotivoDaRecusa(ResultadoDoAcesso resultado, string codigo)
    {
        Cenario cenario = new(resultado);
        Result<ListarRevisoesResult> resposta = await ListarRevisoesQueryHandler.Handle(new(null, null, 10, PaginationDirection.Next),
            cenario.Repositorio, cenario.Verificador, cenario.Relogio, CancellationToken.None);
        resposta.Error!.Code.Should().Be(codigo);
    }

    [Theory]
    [InlineData(ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente, ErrosDoAcesso.CodigoAceiteDoTermoDeConfidencialidadePendente)]
    [InlineData(ResultadoDoAcesso.Negado, RevisaoErrorCodes.SemPermissao)]
    public async Task Obter_SemAcesso_PreservaOMotivoDaRecusa(ResultadoDoAcesso resultado, string codigo)
    {
        Cenario cenario = new(resultado);
        Result<RevisaoDeAcessosDto> resposta = await ObterRevisaoQueryHandler.Handle(new(Guid.Empty), cenario.Leitura,
            cenario.Verificador, cenario.Usuario, cenario.Relogio, CancellationToken.None);
        resposta.Error!.Code.Should().Be(codigo);
    }

    [Theory]
    [InlineData(ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente, ErrosDoAcesso.CodigoAceiteDoTermoDeConfidencialidadePendente)]
    [InlineData(ResultadoDoAcesso.Negado, RevisaoErrorCodes.SemPermissao)]
    public async Task Abrir_SemAcesso_PreservaOMotivoDaRecusa(ResultadoDoAcesso resultado, string codigo)
    {
        Cenario cenario = new(resultado);
        Result<RevisaoDeAcessosDto> resposta = await AbrirRevisaoDeAcessosCommandHandler.Handle(new(), cenario.Abertura,
            cenario.Verificador, cenario.Usuario, CancellationToken.None);
        resposta.Error!.Code.Should().Be(codigo);
    }

    [Fact]
    public async Task Listar_ComAcessoEPaginaVazia_DevolvePaginaVazia()
    {
        Cenario cenario = new(ResultadoDoAcesso.Permitido);
        cenario.Repositorio.ListarPaginadoAsync(default!, default, default, default, default, default)
            .ReturnsForAnyArgs((Array.Empty<ResumoDaRevisao>(), null, null));
        Result<ListarRevisoesResult> resposta = await ListarRevisoesQueryHandler.Handle(new(null, null, 10, PaginationDirection.Next),
            cenario.Repositorio, cenario.Verificador, cenario.Relogio, CancellationToken.None);
        resposta.Value!.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Obter_ComAcessoERevisaoInexistente_DevolveNaoEncontrada()
    {
        Cenario cenario = new(ResultadoDoAcesso.Permitido);
        Result<RevisaoDeAcessosDto> resposta = await ObterRevisaoQueryHandler.Handle(new(Guid.Empty), cenario.Leitura,
            cenario.Verificador, cenario.Usuario, cenario.Relogio, CancellationToken.None);
        resposta.Error!.Code.Should().Be(RevisaoErrorCodes.NaoEncontrada);
    }

    [Fact]
    public async Task Listar_ComAcessoERevisao_RegistraARevisaoExibida()
    {
        Cenario cenario = new(ResultadoDoAcesso.Permitido);
        RevisaoDeAcessos revisao = RevisaoDeAcessos.Abrir(new Identidade("emissor", "conta"), [], DateTimeOffset.UnixEpoch);
        cenario.Repositorio.ListarPaginadoAsync(default!, default, default, default, default, default)
            .ReturnsForAnyArgs((new[] { new ResumoDaRevisao(revisao, 0, 0) }, null, null));
        Result<ListarRevisoesResult> resposta = await ListarRevisoesQueryHandler.Handle(new(null, null, 10, PaginationDirection.Next),
            cenario.Repositorio, cenario.Verificador, cenario.Relogio, CancellationToken.None);
        resposta.Value!.Items.Should().ContainSingle();
        await cenario.Verificador.Received(1).RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), Arg.Any<string>(),
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(revisao.Id)), default, default);
    }

    private sealed class Cenario
    {
        public Cenario(ResultadoDoAcesso resultado)
        {
            Verificador.AvaliarAsync(default!, default, default).ReturnsForAnyArgs(chamada => Task.FromResult(
                DecisaoDeAcessoDeTeste.Tomada(resultado, chamada.ArgAt<PermissionRequirement>(0))));
            Usuario.Issuer.Returns("emissor");
            Usuario.UserId.Returns("conta");
            Leitura = new(Repositorio, Substitute.For<IPapelDoRepresentante>());
            Abertura = new(Repositorio, Leitura, new CatalogoDaAplicacao([]), Substitute.For<IUnitOfWork>(), Relogio);
        }

        public IVerificadorDeAcesso Verificador { get; } = Substitute.For<IVerificadorDeAcesso>();
        public IRevisaoDeAcessosRepository Repositorio { get; } = Substitute.For<IRevisaoDeAcessosRepository>();
        public IUserContext Usuario { get; } = Substitute.For<IUserContext>();
        public TimeProvider Relogio { get; } = new CenarioDaGovernancaDaVersao.RelogioFixo(DateTimeOffset.UnixEpoch);
        public LeituraDaRevisao Leitura { get; }
        public AberturaDaRevisao Abertura { get; }
    }
}
