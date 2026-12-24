namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using AwesomeAssertions;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Errors;

/// <summary>
/// O filtro das rotas da agenda: confere as permissões na ordem dada, para na primeira que permite ou no que vale para todas, registra o que
/// conferiu e responde sem revelar se a banca existe.
/// </summary>
public sealed class ExigeAgendaDasBancasTests
{
    private static readonly PermissaoSelecao[] Permissoes =
        [PermissaoSelecao.SessoesDaBancaConduzir, PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.SessoesDaBancaConsultar];

    private readonly BancaComSessoesNaConfiguracaoDeTeste _banca = new();
    private readonly IVerificadorDeAcesso _verificador = Substitute.For<IVerificadorDeAcesso>();
    private readonly List<PermissaoSelecao> _conferidas = [];

    [Fact(DisplayName = "Quem conduz a banca entra pela permissão de conduzir, e as outras nem são conferidas")]
    public async Task OnAuthorization_QuemConduz_EntraPelaPermissaoDeConduzir()
    {
        Responder(ResultadoDoAcesso.Permitido, ResultadoDoAcesso.Permitido, ResultadoDoAcesso.Permitido);

        AuthorizationFilterContext contexto = await FiltrarAsync();

        _conferidas.Should().Equal(PermissaoSelecao.SessoesDaBancaConduzir);
        AcessoAAgendaDasBancas acesso = AcessoAAgendaNaRequisicao.Acesso(contexto.HttpContext);
        (acesso.PelaConducao, acesso.PodeAgendar, acesso.ComoBanca).Should().Be((true, true, true));
    }

    [Fact(DisplayName = "Quem agenda entra pela permissão de agendar e, designado à banca, lê quem está nela pela de consultar")]
    public async Task OnAuthorization_QuemAgenda_EntraPelaPermissaoDeAgendar()
    {
        Responder(ResultadoDoAcesso.Negado, ResultadoDoAcesso.Permitido, ResultadoDoAcesso.Permitido);

        AuthorizationFilterContext contexto = await FiltrarAsync();

        contexto.Result.Should().BeNull();
        _conferidas.Should().Equal(PermissaoSelecao.SessoesDaBancaConduzir, PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.SessoesDaBancaConsultar);
        AcessoAAgendaDasBancas acesso = AcessoAAgendaNaRequisicao.Acesso(contexto.HttpContext);
        (acesso.PelaConducao, acesso.PodeAgendar, acesso.ComoBanca, acesso.Ato.Vinculos.BancaId).Should().Be((false, true, false, _banca.BancaId));
    }

    [Fact(DisplayName = "Quem só consulta entra pela permissão de consultar, na unidade da fase e na banca da rota")]
    public async Task OnAuthorization_QuemSoConsulta_EntraPelaPermissaoDeConsultar()
    {
        Responder(ResultadoDoAcesso.Negado, ResultadoDoAcesso.Negado, ResultadoDoAcesso.Permitido);

        AuthorizationFilterContext contexto = await FiltrarAsync();

        contexto.Result.Should().BeNull();
        _conferidas.Should().Equal(PermissaoSelecao.SessoesDaBancaConduzir, PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.SessoesDaBancaConsultar);
        AcessoAAgendaDasBancas acesso = AcessoAAgendaNaRequisicao.Acesso(contexto.HttpContext);
        (acesso.PelaConducao, acesso.PodeAgendar, acesso.ComoBanca).Should().Be((false, false, true));
        acesso.Decisao.Requisito.Permissao.Should().Be(PermissaoSelecao.SessoesDaBancaConsultar.Codigo);
        (acesso.Decisao.Resource.UnidadeProprietariaId, acesso.Decisao.Resource.ProcessoId, acesso.Decisao.Resource.Banca!.BancaId)
            .Should().Be((UnidadesDeTeste.Ceps.OrigemId, _banca.ProcessoId, _banca.BancaId));
    }

    [Theory(DisplayName = "O impedimento e a identidade incompleta valem para todas as permissões, e as seguintes não são conferidas")]
    [InlineData(ResultadoDoAcesso.Impedido, typeof(ObjectResult))]
    [InlineData(ResultadoDoAcesso.IdentidadeIncompleta, typeof(ChallengeResult))]
    public async Task OnAuthorization_RecusaQueValeParaTodas_NaoConfereAsSeguintes(ResultadoDoAcesso primeira, Type resposta)
    {
        Responder(primeira, ResultadoDoAcesso.Permitido, ResultadoDoAcesso.Permitido);

        AuthorizationFilterContext contexto = await FiltrarAsync();

        contexto.Result.Should().BeAssignableTo(resposta);
        _conferidas.Should().Equal(PermissaoSelecao.SessoesDaBancaConduzir);
    }

    [Fact(DisplayName = "Sem nenhuma das permissões, a resposta é a do processo inexistente, sem guardar o acesso")]
    public async Task OnAuthorization_SemPermissao_RespondeComoProcessoInexistente()
    {
        Responder(ResultadoDoAcesso.Negado, ResultadoDoAcesso.Negado, ResultadoDoAcesso.Negado);

        AuthorizationFilterContext contexto = await FiltrarAsync();

        Status(contexto).Should().Be(StatusCodes.Status404NotFound);
        contexto.HttpContext.Response.Headers.CacheControl.ToString().Should().Be("no-store");
        FluentActions.Invoking(() => AcessoAAgendaNaRequisicao.Acesso(contexto.HttpContext)).Should().Throw<InvalidOperationException>();
        await _verificador.Received(1).RegistrarDesfechoAsync(
            Arg.Is<IReadOnlyList<DecisaoDeAcesso>>(decisoes => decisoes.Count == 3), IntencaoDoRegistro.Pedido, Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "O lugar que não existe responde como o processo inexistente, sem conferir permissão")]
    [InlineData("processoSeletivoId")]
    [InlineData("faseId")]
    [InlineData("etapaId")]
    [InlineData("bancaId")]
    public async Task OnAuthorization_LugarInexistente_NaoConferePermissao(string ausente)
    {
        Responder(ResultadoDoAcesso.Permitido, ResultadoDoAcesso.Permitido, ResultadoDoAcesso.Permitido);

        AuthorizationFilterContext contexto = await FiltrarAsync(ausente);

        Status(contexto).Should().Be(StatusCodes.Status404NotFound);
        _conferidas.Should().BeEmpty();
    }

    [Fact(DisplayName = "Se o registro do acesso não é gravado, nada é liberado")]
    public async Task OnAuthorization_RegistroFalho_NaoGuardaOAcesso()
    {
        Responder(ResultadoDoAcesso.Permitido, ResultadoDoAcesso.Permitido, ResultadoDoAcesso.Permitido);
        _verificador.RegistrarDesfechoAsync(default!, default, default).ThrowsAsyncForAnyArgs(new RegistroDeAcessoNaoGravadoException());
        AuthorizationFilterContext contexto = Contexto(null);

        await Exigencia().Invoking(filtro => filtro.OnAuthorizationAsync(contexto)).Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();

        contexto.HttpContext.Items.Should().BeEmpty();
        contexto.HttpContext.Response.Headers.CacheControl.ToString().Should().Be("no-store");
    }

    [Fact(DisplayName = "Quem só agenda recebe 404, e ao registro vão só as duas negativas")]
    public async Task OnAuthorization_SoComAgendar_RecusaERegistraSoAsNegativas()
    {
        ResponderAUnidade(consultar: ResultadoDoAcesso.Negado, indicar: ResultadoDoAcesso.Negado);

        AuthorizationFilterContext contexto = await FiltrarDaUnidadeAsync();

        Status(contexto).Should().Be(StatusCodes.Status404NotFound);
        contexto.HttpContext.Items.Should().BeEmpty();
        await _verificador.Received(1).RegistrarDesfechoAsync(Arg.Any<IReadOnlyList<DecisaoDeAcesso>>(), Arg.Any<IntencaoDoRegistro>(), Arg.Any<CancellationToken>());
        await _verificador.Received(1).RegistrarDesfechoAsync(
            Arg.Is<IReadOnlyList<DecisaoDeAcesso>>(decisoes => decisoes.Count == 2 && !decisoes.OfType<DecisaoPermitida>().Any()),
            IntencaoDoRegistro.Pedido, Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "Quem agenda e está designado ou indica a banca entra: o pedido é registrado como de agendar, e a leitura vale pela segunda")]
    [InlineData(ResultadoDoAcesso.Permitido, PermissaoSelecao.SessoesDaBancaConsultar)]
    [InlineData(ResultadoDoAcesso.Negado, PermissaoSelecao.BancasIndicar)]
    public async Task OnAuthorization_ComQuemDeixaLer_GuardaADecisaoDaLeitura(ResultadoDoAcesso consultar, PermissaoSelecao quemDeixaLer)
    {
        ResponderAUnidade(consultar, indicar: ResultadoDoAcesso.Permitido);

        AuthorizationFilterContext contexto = await FiltrarDaUnidadeAsync();

        contexto.Result.Should().BeNull();
        AcessoAAgendaDasBancas acesso = AcessoAAgendaNaRequisicao.Acesso(contexto.HttpContext);
        (acesso.Decisao.Requisito.Permissao, acesso.DecisaoDaLeitura.Requisito.Permissao).Should()
            .Be((PermissaoSelecao.SessoesDaBancaAgendar.Codigo, quemDeixaLer.Codigo));
        await _verificador.Received(1).RegistrarDesfechoAsync(Arg.Any<IReadOnlyList<DecisaoDeAcesso>>(), Arg.Any<IntencaoDoRegistro>(), Arg.Any<CancellationToken>());
        string agendar = PermissaoSelecao.SessoesDaBancaAgendar.Codigo;
        await _verificador.Received(1).RegistrarDesfechoAsync(
            Arg.Is<IReadOnlyList<DecisaoDeAcesso>>(decisoes => decisoes.OfType<DecisaoPermitida>().Single().Requisito.Permissao == agendar),
            IntencaoDoRegistro.Pedido, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O impedimento na segunda conferência responde 403")]
    public async Task OnAuthorization_ImpedidoNaSegundaConferencia_Responde403()
    {
        ResponderAUnidade(consultar: ResultadoDoAcesso.Impedido, indicar: ResultadoDoAcesso.Permitido);

        AuthorizationFilterContext contexto = await FiltrarDaUnidadeAsync();

        contexto.Result.Should().BeAssignableTo<ObjectResult>();
        Status(contexto).Should().Be(StatusCodes.Status403Forbidden);
        contexto.HttpContext.Items.Should().BeEmpty();
    }

    // Conduzir negado e agendar permitido, como na unidade; a segunda conferência responde o que o teste disser.
    private void ResponderAUnidade(ResultadoDoAcesso consultar, ResultadoDoAcesso indicar) =>
        _verificador.AvaliarAsync(default!, default, default).ReturnsForAnyArgs(chamada =>
        {
            PermissionRequirement requisito = chamada.Arg<PermissionRequirement>();
            ResultadoDoAcesso resultado = requisito.Permissao == PermissaoSelecao.SessoesDaBancaAgendar.Codigo ? ResultadoDoAcesso.Permitido
                : requisito.Permissao == PermissaoSelecao.SessoesDaBancaConsultar.Codigo ? consultar
                : requisito.Permissao == PermissaoSelecao.BancasIndicar.Codigo ? indicar
                : ResultadoDoAcesso.Negado;
            return DecisaoDeAcessoDeTeste.Tomada(resultado, requisito, chamada.Arg<ResourceContext?>());
        });

    private async Task<AuthorizationFilterContext> FiltrarDaUnidadeAsync()
    {
        AuthorizationFilterContext contexto = Contexto(null);
        ExigeAgendaDasBancasAttribute filtro = new(PermissaoSelecao.SessoesDaBancaConduzir, PermissaoSelecao.SessoesDaBancaAgendar);
        await filtro.OnAuthorizationAsync(contexto);
        return contexto;
    }

    [Fact]
    public void Construtor_SemPermissao_Recusa() =>
        FluentActions.Invoking(static () => new ExigeAgendaDasBancasAttribute()).Should().Throw<ArgumentException>();

    private static ExigeAgendaDasBancasAttribute Exigencia() => new([.. Permissoes]);

    private static int? Status(AuthorizationFilterContext contexto) =>
        contexto.Result.Should().BeAssignableTo<Microsoft.AspNetCore.Mvc.Infrastructure.IStatusCodeActionResult>().Which.StatusCode;

    private void Responder(ResultadoDoAcesso conduzir, ResultadoDoAcesso agendar, ResultadoDoAcesso consultar)
    {
        ResultadoDoAcesso[] resultados = [conduzir, agendar, consultar];
        _verificador.AvaliarAsync(default!, default, default).ReturnsForAnyArgs(chamada =>
        {
            PermissionRequirement requisito = chamada.Arg<PermissionRequirement>();
            int posicao = Array.FindIndex(Permissoes, permissao => permissao.Codigo == requisito.Permissao);
            _conferidas.Add(Permissoes[posicao]);
            return DecisaoDeAcessoDeTeste.Tomada(resultados[posicao], requisito, chamada.Arg<ResourceContext?>());
        });
    }

    private async Task<AuthorizationFilterContext> FiltrarAsync(string? ausente = null)
    {
        AuthorizationFilterContext contexto = Contexto(ausente);
        await Exigencia().OnAuthorizationAsync(contexto);
        return contexto;
    }

    private AuthorizationFilterContext Contexto(string? ausente)
    {
        ServiceCollection servicos = new();
        servicos.AdicionarServicoDeTeste(ServiceDescriptor.Singleton(_verificador));
        servicos.AdicionarServicoDeTeste(ServiceDescriptor.Singleton(MapperDoModuloDeTeste.Criar()));
        servicos.AdicionarServicoDeTeste(ServiceDescriptor.Singleton(_banca.Resolvedor()));
        RouteData rota = new(new RouteValueDictionary
        {
            ["processoSeletivoId"] = _banca.ProcessoId,
            ["faseId"] = _banca.FaseId,
            ["etapaId"] = _banca.EtapaId,
            ["bancaId"] = _banca.BancaId,
        });
        if (ausente is not null) rota.Values[ausente] = Guid.CreateVersion7();
        return new(new ActionContext(new DefaultHttpContext { RequestServices = servicos.BuildServiceProvider() }, rota, new ActionDescriptor()), []);
    }
}
