namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ConvocadosDaBiopsicossocial;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.ConvocadosDaBiopsicossocial;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class AcessoAosConvocadosTests
{
    private readonly CenarioDosConvocados _cenario = new();

    [Fact(DisplayName = "Quem integra a banca biopsicossocial, em exercício ou não, passa, e o pedido é registrado uma vez")]
    public async Task Exigir_IntegranteDaBanca_PermiteERegistra()
    {
        _cenario.Dados.Convocada(CenarioDosConvocados.Pcd);
        AcessoAChamadaDaBiopsicossocial emExercicio = await _cenario.ExigirNaChamadaAsync();
        await PedidosRegistrados(1);

        _cenario.Acesso = CenarioDosConvocados.ComAPermissao().IntegraSemExercicio(_cenario.Biopsicossocial.Id);
        AcessoAChamadaDaBiopsicossocial semExercicio = await _cenario.ExigirNaChamadaAsync();

        emExercicio.Resultado.Should().Be(ResultadoDoAcesso.Permitido);
        emExercicio.Chamada!.Id.Should().Be(_cenario.Dados.ChamadaAtual.ChamadaId);
        semExercicio.Resultado.Should().Be(ResultadoDoAcesso.Permitido);
        await PedidosRegistrados(1);
    }

    [Fact(DisplayName = "Quem integra a banca biopsicossocial que decide por votação também passa")]
    public async Task Exigir_BancaQueVota_Permite()
    {
        CenarioDosConvocados cenario = new(comVotacao: true);
        cenario.Dados.Convocada(CenarioDosConvocados.Pcd);

        (await cenario.ExigirNaChamadaAsync()).Resultado.Should().Be(ResultadoDoAcesso.Permitido);
    }

    [Fact(DisplayName = "Quem só é da banca de heteroidentificação é recusado antes de ler chamada ou convocado")]
    public async Task Exigir_SoHeteroidentificacao_RecusaSemLer()
    {
        _cenario.Dados.Convocada(CenarioDosConvocados.Pcd);
        _cenario.Acesso = CenarioDosConvocados.ComAPermissao().DesignadaA(_cenario.Heteroidentificacao.Id);

        await DeveRecusarSemLerAsync(ResultadoDoAcesso.Negado);
        await PedidosRegistrados(1);
    }

    [Fact(DisplayName = "A designação sem a permissão nova, só com a de avaliar, é recusada")]
    public async Task Exigir_SoComAvaliar_Recusa()
    {
        _cenario.Acesso = new DecisoesDeAcessoDeTeste("banca.ficticia", PermissaoSelecao.AvaliacoesAvaliar).DesignadaA(_cenario.Biopsicossocial.Id);

        await DeveRecusarSemLerAsync(ResultadoDoAcesso.Negado);
    }

    [Fact(DisplayName = "A permissão sem designação a banca biopsicossocial é recusada")]
    public async Task Exigir_SoAPermissao_Recusa()
    {
        _cenario.Acesso = CenarioDosConvocados.ComAPermissao();

        await DeveRecusarSemLerAsync(ResultadoDoAcesso.Negado);
    }

    [Fact(DisplayName = "Quem está inscrito no processo é impedido, sem leitura")]
    public async Task Exigir_Inscrito_Impede()
    {
        _cenario.Acesso.InscritaNoProcesso();

        await DeveRecusarSemLerAsync(ResultadoDoAcesso.Impedido);
    }

    [Fact(DisplayName = "O processo que não existe é negado como os demais")]
    public async Task Exigir_ProcessoInexistente_Nega() =>
        (await _cenario.ExigirAsync(Guid.CreateVersion7())).Should().Be(ResultadoDoAcesso.Negado);

    [Fact(DisplayName = "A chamada futura não existe para a consulta até o instante da publicação")]
    public async Task Exigir_ChamadaFutura_NegaAtePublicar()
    {
        _cenario.Dados.Convocada(CenarioDosConvocados.Pcd);
        DateTimeOffset publicacao = _cenario.Dados.ChamadaAtual.PublicadaEm;
        _cenario.Relogio.AdjustTime(publicacao.AddTicks(-1));
        AcessoAChamadaDaBiopsicossocial antes = await _cenario.ExigirNaChamadaAsync();
        _cenario.Relogio.AdjustTime(publicacao);

        antes.Should().Be(new AcessoAChamadaDaBiopsicossocial(ResultadoDoAcesso.Negado, null));
        (await _cenario.ExigirNaChamadaAsync()).Resultado.Should().Be(ResultadoDoAcesso.Permitido);
    }

    [Fact(DisplayName = "A chamada que não é do processo é negada")]
    public async Task Exigir_ChamadaDeOutroProcesso_Nega()
    {
        _cenario.Dados.Convocada(CenarioDosConvocados.Pcd);

        (await _cenario.ExigirNaChamadaAsync(Guid.CreateVersion7())).Resultado.Should().Be(ResultadoDoAcesso.Negado);
    }

    [Fact(DisplayName = "A chamada sem ninguém em modalidade que a avaliação atende é negada")]
    public async Task Exigir_ChamadaSemConvocadosDaAvaliacao_Nega()
    {
        _cenario.Dados.Convocada(CenarioDosConvocados.ForaDaAvaliacao);

        (await _cenario.ExigirNaChamadaAsync()).Resultado.Should().Be(ResultadoDoAcesso.Negado);
    }

    [Fact(DisplayName = "Quem perde a designação depois da primeira decisão não recebe a relação, o resumo nem as chamadas")]
    public async Task Consultas_DesignacaoEncerradaNoIntervalo_Recusam()
    {
        _cenario.QueInformou("VISUAL");
        _cenario.Acesso = CenarioDosConvocados.ComAPermissao();
        string codigo = AcessoAoProcesso.NaoEncontrado().Code;

        (await _cenario.ListarAsync()).Error!.Code.Should().Be(codigo);
        (await _cenario.ResumirAsync()).Error!.Code.Should().Be(codigo);
        (await _cenario.ListarChamadasAsync()).Error!.Code.Should().Be(codigo);
        await PedidosRegistrados(3);
        _cenario.Dados.Dados.Respostas.ReceivedCalls().Should().BeEmpty();
        _cenario.Dados.Numeros.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "A banca biopsicossocial declarada só na fase não dá acesso")]
    public void Contextos_BancaDaFase_Nenhum()
    {
        ConfiguracaoPublicada configuracao = new ConfiguracaoComBancasDeTeste()
            .ComBancaNaFase("bio", TipoDeBanca.AvaliacaoBiopsicossocial, [CenarioDosConvocados.Pcd]).Configuracao();

        BancaQueAnalisaCadastros.QueFazemAvaliacaoBiopsicossocial(configuracao).Should().BeEmpty();
    }

    [Theory(DisplayName = "Sem banca que permita, o pedido registra a recusa de cada banca em uma só chamada, com o motivo de cada uma")]
    [InlineData(ResultadoDoAcesso.Negado, ResultadoDoAcesso.Impedido)]
    [InlineData(ResultadoDoAcesso.Impedido, ResultadoDoAcesso.Negado)]
    public async Task Exigir_SemBancaQuePermita_RegistraAsDuasRecusas(ResultadoDoAcesso naPrimeira, ResultadoDoAcesso naSegunda)
    {
        (CenarioDosConvocados cenario, BancaDaEtapa outra) = CenarioComDuasBancas();
        Responder(cenario, cenario.Biopsicossocial.Id, naPrimeira);
        Responder(cenario, outra.Id, naSegunda);

        (await cenario.ExigirAsync()).Should().Be(ResultadoDoAcesso.Impedido);

        await ConferirRegistrosAsync(cenario, (cenario.Biopsicossocial.Id, naPrimeira), (outra.Id, naSegunda));
    }

    [Theory(DisplayName = "A decisão de novo sem banca que permita registra a recusa de cada banca em uma só chamada, sem ler dado")]
    [InlineData(ResultadoDoAcesso.Negado, ResultadoDoAcesso.Impedido)]
    [InlineData(ResultadoDoAcesso.Impedido, ResultadoDoAcesso.Negado)]
    public async Task Decidir_SemBancaQuePermita_RegistraAsDuasRecusasSemLer(ResultadoDoAcesso naPrimeira, ResultadoDoAcesso naSegunda)
    {
        (CenarioDosConvocados cenario, BancaDaEtapa outra) = CenarioComDuasBancas();
        Responder(cenario, cenario.Biopsicossocial.Id, naPrimeira);
        Responder(cenario, outra.Id, naSegunda);

        (await cenario.DecidirAsync()).IsFailure.Should().BeTrue();

        await ConferirRegistrosAsync(cenario, (cenario.Biopsicossocial.Id, naPrimeira), (outra.Id, naSegunda));
        cenario.Dados.Chamadas.ReceivedCalls().Should().BeEmpty();
        cenario.Dados.Convocacoes.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "A permissão só na segunda banca basta, e o pedido registra apenas a permitida")]
    public async Task Exigir_PermitidaSoNaSegundaBanca_RegistraSoAPermitida()
    {
        (CenarioDosConvocados cenario, BancaDaEtapa outra) = CenarioComDuasBancas();
        cenario.Acesso = CenarioDosConvocados.ComAPermissao().DesignadaA(outra.Id);

        (await cenario.ExigirAsync()).Should().Be(ResultadoDoAcesso.Permitido);

        await ConferirRegistrosAsync(cenario, (outra.Id, ResultadoDoAcesso.Permitido));
    }

    [Fact(DisplayName = "A decisão de novo com permissão só na segunda banca não registra nada")]
    public async Task Decidir_PermitidaSoNaSegundaBanca_NaoRegistra()
    {
        (CenarioDosConvocados cenario, BancaDaEtapa outra) = CenarioComDuasBancas();
        cenario.Acesso = CenarioDosConvocados.ComAPermissao().DesignadaA(outra.Id);

        (await cenario.DecidirAsync()).IsSuccess.Should().BeTrue();

        await cenario.Verificador.DidNotReceiveWithAnyArgs().RegistrarDesfechoAsync(default!, default, default);
    }

    private static (CenarioDosConvocados Cenario, BancaDaEtapa Outra) CenarioComDuasBancas()
    {
        CenarioDosConvocados cenario = new(publicar: false);
        BancaDaEtapa outra = cenario.Dados.Banca("outra_bio", TipoDeBanca.AvaliacaoBiopsicossocial, CenarioDosConvocados.Pcd);
        cenario.Dados.ComEtapas(CenarioDaIndicacao.Etapa(1, cenario.Biopsicossocial), CenarioDaIndicacao.Etapa(2, outra));
        cenario.Acesso = CenarioDosConvocados.ComAPermissao();
        return (cenario, outra);
    }

    private static void Responder(CenarioDosConvocados cenario, Guid bancaId, ResultadoDoAcesso resultado) => cenario.Verificador
        .AvaliarAsync(
            PermissaoSelecao.ConvocadosDaAvaliacaoBiopsicossocialConsultar.Requisito,
            Arg.Is<ResourceContext?>(recurso => EhDaBanca(recurso, bancaId)),
            Arg.Any<CancellationToken>())
        .Returns(chamada => DecisaoDeAcessoDeTeste.Tomada(resultado, chamada.Arg<PermissionRequirement>(), chamada.Arg<ResourceContext?>()));

    private static bool EhDaBanca(ResourceContext? recurso, Guid bancaId) => recurso?.Banca?.BancaId == bancaId;

    private static async Task ConferirRegistrosAsync(CenarioDosConvocados cenario, params (Guid Banca, ResultadoDoAcesso Resultado)[] esperadas)
    {
        await cenario.Verificador.Received(1).RegistrarDesfechoAsync(
            Arg.Is<IReadOnlyCollection<DecisaoDeAcesso>>(decisoes => decisoes.Count == esperadas.Length
                && decisoes.Zip(esperadas).All(par => par.First.Resultado == par.Second.Resultado
                    && EhDaBanca(Recurso(par.First), par.Second.Banca))),
            IntencaoDoRegistro.Pedido, Arg.Any<CancellationToken>());
        await cenario.Verificador.ReceivedWithAnyArgs(1).RegistrarDesfechoAsync(default!, default, default);
    }

    private static ResourceContext? Recurso(DecisaoDeAcesso decisao) => decisao switch
    {
        DecisaoPermitida permitida => permitida.Resource,
        DecisaoNegada negada => negada.Resource,
        _ => null,
    };

    private async Task DeveRecusarSemLerAsync(ResultadoDoAcesso esperado)
    {
        AcessoAChamadaDaBiopsicossocial acesso = await _cenario.ExigirNaChamadaAsync();

        acesso.Should().Be(new AcessoAChamadaDaBiopsicossocial(esperado, null));
        _cenario.Dados.Chamadas.ReceivedCalls().Should().BeEmpty();
        _cenario.Dados.Convocacoes.ReceivedCalls().Should().BeEmpty();
    }

    private Task PedidosRegistrados(int quantos) => _cenario.Verificador.Received(quantos).RegistrarDesfechoAsync(
        Arg.Is<IReadOnlyCollection<DecisaoDeAcesso>>(static decisoes => decisoes.Count == 1), IntencaoDoRegistro.Pedido, Arg.Any<CancellationToken>());
}
