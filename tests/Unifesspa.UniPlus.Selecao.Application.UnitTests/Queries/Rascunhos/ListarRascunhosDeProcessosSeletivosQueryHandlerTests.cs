namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.Rascunhos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.ValueObjects;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Selecao.Application.Queries.Rascunhos;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class ListarRascunhosDeProcessosSeletivosQueryHandlerTests
{
    private readonly IRascunhoDeProcessoSeletivoRepository _repositorio = Substitute.For<IRascunhoDeProcessoSeletivoRepository>();
    private readonly IConcessoesAtivasDoSujeito _concessoes = Substitute.For<IConcessoesAtivasDoSujeito>();
    private readonly IVerificadorDeAcesso _verificador = Substitute.For<IVerificadorDeAcesso>();
    private readonly IUserContext _usuario = Substitute.For<IUserContext>();
    private static readonly ListarRascunhosDeProcessosSeletivosQuery Consulta = new(null, null, 20, PaginationDirection.Next);

    public ListarRascunhosDeProcessosSeletivosQueryHandlerTests()
    {
        _usuario.IsAuthenticated.Returns(true);
        _usuario.Issuer.Returns("https://issuer");
        _usuario.UserId.Returns("conta-teste");
        _repositorio.ListarPaginadoAsync(default, default, default, default, default!, default)
            .ReturnsForAnyArgs((Array.Empty<ResumoDoRascunhoDeProcessoSeletivo>(), null, null));
    }

    [Fact]
    public async Task Handle_ComUnidadesPermitidasENegadas_ConsultaSomenteAsPermitidas()
    {
        Guid permitida = Guid.NewGuid();
        Guid negada = Guid.NewGuid();
        Conceder(permitida, negada);
        _verificador.PodeAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Negado);
        _verificador.PodeAsync(Arg.Any<PermissionRequirement>(), Arg.Is<ResourceContext?>(r => r!.UnidadeProprietariaId == permitida), Arg.Any<CancellationToken>())
            .Returns(ResultadoDoAcesso.Permitido);
        await Consultar();
        await _repositorio.Received(1).ListarPaginadoAsync(null, null, 20, PaginationDirection.Next,
            Arg.Is<IReadOnlyCollection<Guid>>(u => u.Count == 1 && u.Contains(permitida)), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ComConcessao_ResolvePermissaoAntesDeLerRascunhos()
    {
        Guid unidade = Guid.NewGuid();
        Conceder(unidade);
        _verificador.PodeAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Permitido);
        await Consultar();
        Received.InOrder(() =>
        {
            _ = _concessoes.ListarAsync(Arg.Any<UsuarioRef>(), Arg.Any<CancellationToken>());
            _ = _verificador.PodeAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>());
            _ = _repositorio.ListarPaginadoAsync(null, null, 20, PaginationDirection.Next, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task Handle_ComIdentidadeIncompleta_ConsultaComUnidadesVaziasSemLerConcessoes()
    {
        _usuario.UserId.Returns((string?)null);
        await Consultar();
        await _concessoes.DidNotReceiveWithAnyArgs().ListarAsync(default!, default);
        await _repositorio.Received(1).ListarPaginadoAsync(null, null, 20, PaginationDirection.Next,
            Arg.Is<IReadOnlyCollection<Guid>>(u => u.Count == 0), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ComResumo_ProjetaOsCincoCampos()
    {
        ResumoDoRascunhoDeProcessoSeletivo resumo = CriarResumo();
        _repositorio.ListarPaginadoAsync(default, default, default, default, default!, default)
            .ReturnsForAnyArgs((new[] { resumo }, null, null));
        ListarRascunhosDeProcessosSeletivosResult resultado = await Consultar();
        resultado.Items.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            resumo.Id,
            resumo.Nome,
            resumo.UnidadeAdministradoraOrigemId,
            resumo.Revisao,
            AtualizadoEm = resumo.UltimaGravacaoEm,
        });
    }

    private static ResumoDoRascunhoDeProcessoSeletivo CriarResumo() => new()
    {
        Id = Guid.NewGuid(),
        Nome = "Seleção",
        UnidadeAdministradoraOrigemId = Guid.NewGuid(),
        Revisao = 3,
        UltimaGravacaoEm = new DateTimeOffset(2025, 1, 2, 0, 0, 0, TimeSpan.Zero),
    };

    private void Conceder(params Guid[] unidades) =>
        _concessoes.ListarAsync(Arg.Any<UsuarioRef>(), Arg.Any<CancellationToken>()).Returns(
            unidades.Select(u => new ConcessaoAtiva(Guid.NewGuid(), Guid.NewGuid(), null, "Perfil", u, false, null, [])).ToArray());

    private Task<ListarRascunhosDeProcessosSeletivosResult> Consultar() =>
        ListarRascunhosDeProcessosSeletivosQueryHandler.Handle(Consulta, _repositorio, _concessoes, _verificador, _usuario, CancellationToken.None);
}
