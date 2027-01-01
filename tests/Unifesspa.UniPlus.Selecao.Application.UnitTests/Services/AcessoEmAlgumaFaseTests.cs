namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada.CenarioDoResultadoDaChamada;

public sealed class AcessoEmAlgumaFaseTests
{
    private readonly CenarioDoResultadoDaChamada _cenario = new();
    private readonly FaseCronograma _doCeps = Fase("analise", "ANALISE", 1, Guid.CreateVersion7(), UnidadesDeTeste.Ceps);
    private readonly FaseCronograma _daCga = Fase(Matricula, "MATRICULA", 2, Guid.CreateVersion7(), UnidadesDeTeste.Cga);

    [Fact(DisplayName = "A permissão só na segunda fase basta, e o único registro é o dela, na unidade que a conduz")]
    public async Task Exigir_PermitidaSoNaSegundaFase_PermitidoERegistraASegunda()
    {
        _cenario.Publicar(new(_daCga, _doCeps));
        Responder(_doCeps, ResultadoDoAcesso.Negado);
        Responder(_daCga, ResultadoDoAcesso.Permitido);

        (await ExigirAsync()).Should().Be(ResultadoDoAcesso.Permitido);

        await ConferirRegistrosAsync((_daCga, ResultadoDoAcesso.Permitido));
    }

    [Theory(DisplayName = "Sem fase que permita, vale a recusa mais específica, e a recusa de cada fase é registrada em uma só chamada")]
    [InlineData(ResultadoDoAcesso.Negado, ResultadoDoAcesso.Impedido)]
    [InlineData(ResultadoDoAcesso.Impedido, ResultadoDoAcesso.Negado)]
    public async Task Exigir_SemFaseQuePermita_RegistraAsDuasRecusas(ResultadoDoAcesso naPrimeira, ResultadoDoAcesso naSegunda)
    {
        _cenario.Publicar(new(_doCeps, _daCga));
        Responder(_doCeps, naPrimeira);
        Responder(_daCga, naSegunda);

        (await ExigirAsync()).Should().Be(ResultadoDoAcesso.Impedido);

        await ConferirRegistrosAsync((_doCeps, naPrimeira), (_daCga, naSegunda));
    }

    [Fact(DisplayName = "A identidade incompleta encerra a decisão na primeira fase")]
    public async Task Exigir_IdentidadeIncompleta_NaoAvaliaAsOutrasFases()
    {
        _cenario.Publicar(new(_doCeps, _daCga));
        _cenario.Verificador.AvaliarAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>()).Returns(SemSujeito.Instancia);

        (await ExigirAsync()).Should().Be(ResultadoDoAcesso.IdentidadeIncompleta);

        await _cenario.Verificador.ReceivedWithAnyArgs(1).AvaliarAsync(default!, default, default);
    }

    [Fact(DisplayName = "O processo sem versão vigente e a fase sem unidade são negados sem decidir nem registrar")]
    public async Task Exigir_SemFaseOndeDecidir_NegadoSemRegistro()
    {
        (await ExigirAsync()).Should().Be(ResultadoDoAcesso.Negado);
        _cenario.Publicar(new(Fase(Habilitacao, "HABILITACAO", 1, Guid.CreateVersion7(), unidade: null)));
        (await ExigirAsync()).Should().Be(ResultadoDoAcesso.Negado);

        await _cenario.Verificador.DidNotReceiveWithAnyArgs().AvaliarAsync(default!, default, default);
        await _cenario.Verificador.DidNotReceiveWithAnyArgs().RegistrarDesfechoAsync(default!, default, default);
    }

    [Fact(DisplayName = "A versão vigente que não pode ser lida interrompe como erro, e não vira recusa de acesso")]
    public async Task Exigir_VersaoIlegivel_Interrompe()
    {
        _cenario.TornarIlegivel(_cenario.Publicar(new(_daCga)));

        Func<Task> exigir = ExigirAsync;

        (await exigir.Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Contain("EnvelopeCodec.ConteudoInvalido");
    }

    private Task<ResultadoDoAcesso> ExigirAsync() => new AcessoEmAlgumaFase(_cenario.Vigentes, new RelogioFixo(_cenario.Agora))
        .ExigirAsync(_cenario.Verificador, _cenario.ProcessoId, PermissaoSelecao.DocumentosDaFasePublicar, CancellationToken.None);

    private void Responder(FaseCronograma fase, ResultadoDoAcesso resultado) => _cenario.Verificador
        .AvaliarAsync(
            PermissaoSelecao.DocumentosDaFasePublicar.Requisito, Arg.Is<ResourceContext?>(recurso => EhDaFase(recurso, fase)), Arg.Any<CancellationToken>())
        .Returns(chamada => DecisaoDeAcessoDeTeste.Tomada(resultado, chamada.Arg<PermissionRequirement>(), chamada.Arg<ResourceContext?>()));

    private bool EhDaFase(ResourceContext? recurso, FaseCronograma fase) =>
        recurso?.ResourceId == fase.Id && recurso.UnidadeProprietariaId == fase.UnidadeResponsavel!.OrigemId && recurso.ProcessoId == _cenario.ProcessoId;

    private async Task ConferirRegistrosAsync(params (FaseCronograma Fase, ResultadoDoAcesso Resultado)[] esperados)
    {
        await _cenario.Verificador.Received(1).RegistrarDesfechoAsync(
            Arg.Is<IReadOnlyCollection<DecisaoDeAcesso>>(decisoes => decisoes.Count == esperados.Length
                && decisoes.Zip(esperados).All(par => par.First.Resultado == par.Second.Resultado
                    && EhDaFase(Recurso(par.First), par.Second.Fase))),
            IntencaoDoRegistro.Pedido, Arg.Any<CancellationToken>());
        await _cenario.Verificador.ReceivedWithAnyArgs(1).RegistrarDesfechoAsync(default!, default, default);
    }

    private static ResourceContext? Recurso(DecisaoDeAcesso decisao) => decisao switch
    {
        DecisaoPermitida permitida => permitida.Resource,
        DecisaoNegada negada => negada.Resource,
        _ => null,
    };
}
