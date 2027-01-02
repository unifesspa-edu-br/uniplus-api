namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Portarias;

using AwesomeAssertions;

using NSubstitute;
using NSubstitute.ExceptionExtensions;
using NSubstitute.Extensions;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Portarias;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class RecusasDoAcessoAsPortariasTests
{
    [Theory]
    [InlineData(false, ResultadoDoAcesso.Negado, ResultadoDoAcesso.Impedido)]
    [InlineData(true, ResultadoDoAcesso.Negado, ResultadoDoAcesso.Impedido)]
    [InlineData(false, ResultadoDoAcesso.Impedido, ResultadoDoAcesso.Negado)]
    [InlineData(true, ResultadoDoAcesso.Impedido, ResultadoDoAcesso.Negado)]
    public async Task Abrir_DuasRecusas_RegistraAmbasEDevolveAPrimeira(bool designar, ResultadoDoAcesso primeira, ResultadoDoAcesso segunda)
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar(true);
        IReadOnlyList<AnaliseDoProcesso> analises = (await c.Acesso.LerAsync(c.Processo, default)).Value!;
        ConfigurarDecisoes(c, analises[0].AnaliseId, primeira, segunda);
        Result<AnalisesComAcesso> resultado = await c.Acesso.AbrirAsync(c.Processo, Permissao(designar), default);

        resultado.Error.Should().Be(RecusaEsperada(primeira));
        await c.Verificador.Received(1).RegistrarDesfechoAsync(Arg.Is<IReadOnlyCollection<DecisaoDeAcesso>>(d =>
            d.Count == 2 && d.First().Resultado == primeira && d.Last().Resultado == segunda),
            IntencaoDoRegistro.Pedido, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Abrir_PrimeiraSemUnidade_RegistraOutraEDevolveNaoEncontrado(bool designar)
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar(true);
        IReadOnlyList<AnaliseDoProcesso> analises = (await c.Acesso.LerAsync(c.Processo, default)).Value!;
        c.SemUnidadeDaEtapa = analises[0].EtapaId is not null;
        c.SemUnidadeDaFase = analises[0].EtapaId is null;
        c.PodeDesignar = false;
        Result<AnalisesComAcesso> resultado = await c.Acesso.AbrirAsync(c.Processo, Permissao(designar), default);

        resultado.Error.Should().Be(RecusaEsperada(ResultadoDoAcesso.Negado));
        await c.Verificador.Received(1).RegistrarDesfechoAsync(Arg.Is<IReadOnlyCollection<DecisaoDeAcesso>>(d => d.Count == 1),
            IntencaoDoRegistro.Pedido, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Abrir_UmaPermitida_NaoRegistraRecusas(bool designar)
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar(true);
        c.UnidadePermitida = c.UnidadeDaEtapa;
        Result<AnalisesComAcesso> resultado = await c.Acesso.AbrirAsync(c.Processo, Permissao(designar), default);

        resultado.IsSuccess.Should().BeTrue();
        await c.Verificador.DidNotReceiveWithAnyArgs().RegistrarDesfechoAsync(default!, default, default);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Abrir_NenhumaUnidade_NaoRegistraEDevolveNaoEncontrado(bool designar)
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar(true);
        c.SemUnidadeDaFase = true;
        c.SemUnidadeDaEtapa = true;
        Result<AnalisesComAcesso> resultado = await c.Acesso.AbrirAsync(c.Processo, Permissao(designar), default);

        resultado.Error.Should().Be(RecusaEsperada(ResultadoDoAcesso.Negado));
        await c.Verificador.DidNotReceiveWithAnyArgs().RegistrarDesfechoAsync(default!, default, default);
    }

    [Fact]
    public async Task AbrirPortaria_FalhaNoRegistro_PropagaExcecaoSemLerPortaria()
    {
        CenarioDaConsultaPorPortaria c = CenarioDaConsultaPorPortaria.Criar(true);
        c.PodeDesignar = false;
        c.Verificador.RegistrarDesfechoAsync(default!, default, default).ThrowsAsyncForAnyArgs(new RegistroDeAcessoNaoGravadoException());
        Func<Task> abrir = async () => await c.Acesso.AbrirPortariaAsync(c.Processo, c.Portaria.Id, default);

        await abrir.Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();
        await c.Portarias.DidNotReceiveWithAnyArgs().ListarAnalisesAsync(default, default, default);
        await c.Portarias.DidNotReceiveWithAnyArgs().ObterComPessoasDasAnalisesAsync(default, default, default!, default);
    }

    private static void ConfigurarDecisoes(
        CenarioDaConsultaPorPortaria c, Guid analise, ResultadoDoAcesso primeira, ResultadoDoAcesso segunda) =>
        c.Verificador.Configure().AvaliarAsync(default!, default, default).ReturnsForAnyArgs(chamada => DecisaoDeAcessoDeTeste.Tomada(
            chamada.ArgAt<ResourceContext>(1).ResourceId == analise ? primeira : segunda,
            chamada.Arg<PermissionRequirement>(), chamada.ArgAt<ResourceContext>(1)));

    private static PermissaoSelecao Permissao(bool designar) => designar ? PermissaoSelecao.BancasDesignar : PermissaoSelecao.BancasConsultar;

    private static DomainError RecusaEsperada(ResultadoDoAcesso resultado) =>
        AcessoAoProcesso.RecusaOuNaoEncontrado(resultado, AcessoAoProcesso.NaoEncontrado());
}
