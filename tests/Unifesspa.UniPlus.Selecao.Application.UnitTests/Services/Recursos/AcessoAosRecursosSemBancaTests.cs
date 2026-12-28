namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.FormasDeEncaminhamento;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class AcessoAosRecursosSemBancaTests
{
    private static readonly UnidadeResponsavelSnapshot DaFase = UnidadesDeTeste.Ceps;
    private static readonly UnidadeResponsavelSnapshot DaEtapa = UnidadesDeTeste.Cga;
    private readonly ConfiguracaoPublicada _configuracao;
    private readonly CenarioDaFormaDeEncaminhamento _cenario;

    public AcessoAosRecursosSemBancaTests()
    {
        ConfiguracaoComBancasDeTeste bancas = new ConfiguracaoComBancasDeTeste()
            .ComBancaNaFase("documental", TipoDeBanca.AnaliseDocumental, ["LI_PPI"])
            .ComEtapa(1, TipoDeBanca.Heteroidentificacao, ["LI_PPI"], ["hetero"])
            .ComUnidadeDasBancas("hetero", DaEtapa);
        _configuracao = bancas.Configuracao();
        _cenario = new(bancas);
    }

    [Theory(DisplayName = "Cada unidade alcança somente os lugares sob sua responsabilidade")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DecidirAsync_PermissaoEmUmaUnidade_DevolveSomenteSeusLugares(bool naEtapa)
    {
        _cenario.SoNaUnidade(naEtapa ? DaEtapa : DaFase, PermissaoSelecao.BancasIndicar);
        FaseCronograma fase = _configuracao.Cronograma.CronogramaFases.Single();
        EtapaProcesso etapa = _configuracao.Avaliacao.Etapas.Single();
        AcessoAosRecursosDaFase acesso = await DecidirAsync(_cenario.FaseId);
        acesso.Resultado.Should().Be(ResultadoDoAcesso.Permitido);
        LugarAlcancado lugar = acesso.Fase!.Lugares.Should().ContainSingle().Subject;
        if (naEtapa) lugar.Lugar.Should().Be(LugarDaDecisao.DaEtapa(etapa.Id));
        else lugar.Lugar.TipoFaseOrigemId.Should().NotBeNull();
        lugar.Unidade.UnidadeId.Should().Be((naEtapa ? DaEtapa : DaFase).OrigemId);
        lugar.FaseNome.Should().Be(fase.TipoFaseNome);
        lugar.FaseId.Should().Be(_cenario.FaseId);
        lugar.EtapaNome.Should().Be(naEtapa ? etapa.Nome : null);
    }

    [Fact(DisplayName = "A permissão é consultada uma vez por unidade e registra cada acesso permitido")]
    public async Task DecidirAsync_UnidadesDistintas_ConsultaCadaUmaUmaVez()
    {
        _cenario.Responder(PermissaoSelecao.BancasIndicar, ResultadoDoAcesso.Permitido);
        AcessoAosRecursosDaFase acesso = await DecidirAsync(_cenario.FaseId);
        acesso.Fase!.Lugares.Should().HaveCount(2);
        await _cenario.Acesso.Received(2).AvaliarAsync(PermissaoSelecao.BancasIndicar.Requisito,
            Arg.Any<ResourceContext>(), Arg.Any<CancellationToken>());
        _cenario.Registros.Should().HaveCount(2);
    }

    [Fact(DisplayName = "Fase e etapa na mesma unidade exigem uma única consulta de permissão")]
    public async Task DecidirAsync_LugaresNaMesmaUnidade_ConsultaUmaVez()
    {
        ConfiguracaoComBancasDeTeste bancas = new ConfiguracaoComBancasDeTeste()
            .ComEtapa(1, TipoDeBanca.Heteroidentificacao, ["LI_PPI"], ["hetero"]);
        CenarioDaFormaDeEncaminhamento cenario = new(bancas);
        cenario.Responder(PermissaoSelecao.BancasIndicar, ResultadoDoAcesso.Permitido);
        AcessoAosRecursosDaFase acesso = await new AcessoAosRecursosSemBanca(
            new ConfiguracaoVigenteDoProcesso(cenario.Processos, cenario.Codecs), TimeProvider.System)
            .DecidirAsync(cenario.Acesso, (cenario.ProcessoId, cenario.FaseId), CancellationToken.None);
        acesso.Fase!.Lugares.Should().HaveCount(2);
        await cenario.Acesso.Received(1).AvaliarAsync(PermissaoSelecao.BancasIndicar.Requisito,
            Arg.Any<ResourceContext>(), Arg.Any<CancellationToken>());
        cenario.Registros.Should().ContainSingle();
    }

    [Theory(DisplayName = "Sem acesso a qualquer unidade, devolve a recusa e registra as decisões")]
    [InlineData(ResultadoDoAcesso.Negado)]
    [InlineData(ResultadoDoAcesso.Impedido)]
    public async Task DecidirAsync_SemUnidadePermitida_DevolveRecusa(ResultadoDoAcesso resultado)
    {
        _cenario.Responder(PermissaoSelecao.BancasIndicar, resultado);
        AcessoAosRecursosDaFase acesso = await DecidirAsync(_cenario.FaseId);
        acesso.Should().Be(new AcessoAosRecursosDaFase(resultado, null));
        _cenario.Registros.Should().ContainSingle().Which.Should().HaveCount(2);
    }

    [Fact(DisplayName = "Fase inexistente é negada sem consultar a permissão")]
    public async Task DecidirAsync_FaseInexistente_Nega()
    {
        (await DecidirAsync(Guid.CreateVersion7())).Should().Be(new AcessoAosRecursosDaFase(ResultadoDoAcesso.Negado, null));
        await _cenario.Acesso.DidNotReceiveWithAnyArgs().AvaliarAsync(default!, default, default);
    }

    [Fact(DisplayName = "Processo sem configuração vigente é negado sem consultar a permissão")]
    public async Task DecidirAsync_SemConfiguracaoVigente_Nega()
    {
        _cenario.Processos.ObterVersaoVigenteAsync(default, default, default).ReturnsForAnyArgs((VersaoConfiguracao?)null);
        _cenario.Processos.ExisteAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns(true);
        (await DecidirAsync(_cenario.FaseId)).Should().Be(new AcessoAosRecursosDaFase(ResultadoDoAcesso.Negado, null));
        await _cenario.Acesso.DidNotReceiveWithAnyArgs().AvaliarAsync(default!, default, default);
    }

    [Fact(DisplayName = "Falha na leitura da configuração vigente interrompe o acesso")]
    public async Task DecidirAsync_ConfiguracaoIlegivel_LancaExcecao()
    {
        _cenario.Codecs.LeAVersao(Arg.Any<string>()).Returns(false);
        Func<Task> decidir = async () => await DecidirAsync(_cenario.FaseId);
        await decidir.Should().ThrowAsync<InvalidOperationException>();
    }

    private Task<AcessoAosRecursosDaFase> DecidirAsync(Guid fase) => new AcessoAosRecursosSemBanca(
        new ConfiguracaoVigenteDoProcesso(_cenario.Processos, _cenario.Codecs), TimeProvider.System)
        .DecidirAsync(_cenario.Acesso, (_cenario.ProcessoId, fase), CancellationToken.None);
}
