namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.IndicacaoDaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.FormasDeEncaminhamento;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Quem alcança o quê na indicação quando a etapa declara a unidade que cuida das bancas dela; a fase é do CEPS.</summary>
public sealed class AcessoAIndicacaoDeBancaTests
{
    private const string ChaveDaFase = "fase";
    private static readonly string[] Modalidades = ["LI_PPI"];
    private static readonly UnidadeResponsavelSnapshot DaFase = UnidadesDeTeste.Ceps;
    private static readonly UnidadeResponsavelSnapshot DaEtapa = UnidadesDeTeste.Cga;
    private static readonly Guid Chamada = Guid.CreateVersion7();

    private readonly ConfiguracaoComBancasDeTeste _bancas = new ConfiguracaoComBancasDeTeste()
        .ComBancaNaFase("documental", TipoDeBanca.AnaliseDocumental, Modalidades)
        .ComEtapa(1, TipoDeBanca.Heteroidentificacao, Modalidades, ["hetero"])
        .ComUnidadeDasBancas("hetero", DaEtapa);
    private readonly IChamadasPublicadasReader _chamadas = Substitute.For<IChamadasPublicadasReader>();
    private readonly CenarioDaFormaDeEncaminhamento _cenario;

    public AcessoAIndicacaoDeBancaTests()
    {
        _cenario = new(_bancas);
        _cenario.Responder(PermissaoSelecao.BancasIndicar, ResultadoDoAcesso.Permitido);
        _chamadas.DoProcessoAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns([DaFaseDeChamada(Chamada, ChaveDaFase)]);
    }

    [Fact(DisplayName = "Quem tem a permissão nas duas unidades alcança as análises de cada uma, e o pedido leva o processo e o dado sensível")]
    public async Task Decidir_PermissaoNasDuas_AlcancaTodas()
    {
        AcessoAChamadaNaIndicacao acesso = await DecidirAsync(_cenario.FaseId, Chamada);

        acesso.Resultado.Should().Be(ResultadoDoAcesso.Permitido);
        acesso.Chamada!.Chamada.ChamadaId.Should().Be(Chamada);
        acesso.Chamada.Fase.FaseChave.Should().Be(ChaveDaFase);
        acesso.Chamada.Fase.UnidadesDasAnalises.Should().BeEquivalentTo(new Dictionary<Guid, UnidadeDaFase>
        {
            [_bancas.DaFase("documental")] = new(_cenario.FaseId, DaFase.OrigemId),
            [_bancas.DaEtapa("hetero")] = new(_cenario.FaseId, DaEtapa.OrigemId),
        });
        await _cenario.Acesso.Received(1).AvaliarAsync(PermissaoSelecao.BancasIndicar.Requisito,
            Arg.Is<ResourceContext>(recurso => recurso.UnidadeProprietariaId == DaEtapa.OrigemId && recurso.ProcessoId == _cenario.ProcessoId
                && recurso.ResourceId == _cenario.FaseId && recurso.Sensibilidade == ClassificacaoDeProtecao.Sensivel),
            Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Quem só tem a permissão numa unidade alcança só as análises dela")]
    public async Task Decidir_PermissaoNumaUnidade_AlcancaSoAsDela()
    {
        _cenario.SoNaUnidade(DaEtapa, PermissaoSelecao.BancasIndicar);

        AcessoAFaseNaIndicacao acesso = await NaFaseAsync(_cenario.FaseId);

        acesso.Fase!.UnidadesDasAnalises.Keys.Should().Equal(_bancas.DaEtapa("hetero"));
    }

    [Fact(DisplayName = "A unidade que só cuida de recurso é recusada na indicação, sem ser consultada, mas recebe a análise dela na lista")]
    public async Task Decidir_UnidadeSoComRecurso_Nega()
    {
        ConfiguracaoComBancasDeTeste bancas = new ConfiguracaoComBancasDeTeste()
            .ComBancaNaFase("documental", TipoDeBanca.AnaliseDocumental, Modalidades)
            .ComEtapa(1, TipoDeBanca.AnaliseDeRecursos, Modalidades, ["recursos"])
            .ComUnidadeDasBancas("recursos", DaEtapa);
        CenarioDaFormaDeEncaminhamento cenario = new(bancas);
        cenario.SoNaUnidade(DaEtapa, PermissaoSelecao.BancasIndicar, PermissaoSelecao.BancasConsultar);

        AcessoAFaseNaIndicacao acesso = await AcessoAIndicacaoDeBanca.DecidirNaFaseAsync(
            cenario.Acesso, new(cenario.Analises), (cenario.ProcessoId, cenario.FaseId), CancellationToken.None);

        acesso.Should().Be(new AcessoAFaseNaIndicacao(ResultadoDoAcesso.Negado, null));
        cenario.Registros.Should().ContainSingle().Which.Should().Equal((DaFase.OrigemId, ResultadoDoAcesso.Negado));
        (await cenario.Listar()).Value!.Analises.Should().ContainSingle().Which.BancaDeclaradaId.Should().Be(bancas.DaEtapa("recursos"));
    }

    [Theory(DisplayName = "Sem a permissão em unidade alguma, nenhuma chamada é lida")]
    [InlineData(ResultadoDoAcesso.Negado)]
    [InlineData(ResultadoDoAcesso.Impedido)]
    public async Task Decidir_SemPermissao_NaoLeAChamada(ResultadoDoAcesso desfecho)
    {
        _cenario.Responder(PermissaoSelecao.BancasIndicar, desfecho);

        AcessoAChamadaNaIndicacao acesso = await DecidirAsync(_cenario.FaseId, Chamada);

        acesso.Should().Be(new AcessoAChamadaNaIndicacao(desfecho, null));
        await _chamadas.DidNotReceiveWithAnyArgs().DoProcessoAsync(default, default);
    }

    [Fact(DisplayName = "A fase que o processo não tem é negada sem conferir permissão nem ler chamada")]
    public async Task Decidir_FaseInexistente_Nega()
    {
        AcessoAChamadaNaIndicacao acesso = await DecidirAsync(Guid.CreateVersion7(), Chamada);

        acesso.Should().Be(new AcessoAChamadaNaIndicacao(ResultadoDoAcesso.Negado, null));
        await _cenario.Acesso.DidNotReceiveWithAnyArgs().AvaliarAsync(default!, default, default);
        await _chamadas.DidNotReceiveWithAnyArgs().DoProcessoAsync(default, default);
    }

    [Theory(DisplayName = "A chamada de outra fase e a que o processo não tem são negadas")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Decidir_ChamadaQueNaoEDaFase_Nega(bool deOutraFase)
    {
        Guid pedida = Guid.CreateVersion7();
        _chamadas.DoProcessoAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>())
            .Returns(deOutraFase ? [DaFaseDeChamada(pedida, "outra_fase")] : [DaFaseDeChamada(Chamada, ChaveDaFase)]);

        AcessoAChamadaNaIndicacao acesso = await DecidirAsync(_cenario.FaseId, pedida);

        acesso.Should().Be(new AcessoAChamadaNaIndicacao(ResultadoDoAcesso.Negado, null));
    }

    private static ChamadaPublicadaView DaFaseDeChamada(Guid chamada, string faseChave) => new(chamada, 1, faseChave, Guid.CreateVersion7(),
        CenarioDaIndicacao.Agora, CenarioDaIndicacao.Agora, CenarioDaIndicacao.Agora.AddDays(5), Excluida: false);

    private Task<AcessoAFaseNaIndicacao> NaFaseAsync(Guid fase) => AcessoAIndicacaoDeBanca.DecidirNaFaseAsync(
        _cenario.Acesso, new(_cenario.Analises), (_cenario.ProcessoId, fase), CancellationToken.None);

    private Task<AcessoAChamadaNaIndicacao> DecidirAsync(Guid fase, Guid chamada) => AcessoAIndicacaoDeBanca.DecidirNaChamadaAsync(
        _cenario.Acesso, new(_cenario.Analises), _chamadas, (_cenario.ProcessoId, fase, chamada), CancellationToken.None);
}
