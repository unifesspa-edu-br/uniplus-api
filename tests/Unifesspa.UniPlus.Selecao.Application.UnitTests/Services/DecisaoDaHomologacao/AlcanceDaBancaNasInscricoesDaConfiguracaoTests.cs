namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DecisaoDaHomologacao;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class AlcanceDaBancaNasInscricoesDaConfiguracaoTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FiltroDa_VersaoComBanca_RetornaFiltroSomenteParaBancaPresente(bool presente)
    {
        BancaRequerida banca = ConfiguracaoComConsultaAoInepDeTeste.BancaDeHomologacao("homologacao");
        FaseCronograma fase = ConfiguracaoComConsultaAoInepDeTeste.FaseQueConfirmaOInep("HOMOLOGACAO", 1, 2026, [banca]);
        CenarioDosProdutosPrevistos cenario = new();
        cenario.Cronograma([fase]);
        ConfiguracaoVigente versao = await cenario.VigenteAsync();
        versao.Should().NotBeNull();
        Guid bancaId = presente ? banca.Id : Guid.NewGuid();
        AtoAutorizadoDaBanca ato = new(versao.VersaoConfiguracaoId, new UnidadeDaFase(fase.Id, Guid.NewGuid()), fase.TipoFaseOrigemId,
            VinculosDaBanca.From(fase.Id, bancaId, null, versao.VersaoConfiguracaoId).Value!);
        FiltroDeModalidades? filtro = AlcanceDaBancaNasInscricoes.FiltroDa(versao, ato);
        if (presente) filtro.Should().BeEquivalentTo(FiltroDeModalidades.Ausente);
        else filtro.Should().BeNull();
    }

    [Fact]
    public async Task ModalidadesAsync_FiltroDeclarado_RepassaArgumentosEDevolveResultado()
    {
        IComprovanteDaInscricaoRepository repo = Substitute.For<IComprovanteDaInscricaoRepository>();
        Guid[] ids = [Guid.NewGuid(), Guid.NewGuid()];
        using CancellationTokenSource fonte = new();
        Dictionary<Guid, CodigosDeModalidadeDaInscricao> esperado = new() { [ids[0]] = new(["AC"], []) };
        repo.ObterModalidadesDoComprovanteMaisRecenteAsync(ids, fonte.Token).Returns(esperado);
        IReadOnlyDictionary<Guid, CodigosDeModalidadeDaInscricao> resultado = await new AlcanceDaBancaNasInscricoes(repo)
            .ModalidadesAsync(new(true, ["AC"]), ids, fonte.Token);
        resultado.Should().BeSameAs(esperado);
        await repo.Received(1).ObterModalidadesDoComprovanteMaisRecenteAsync(Arg.Is<IReadOnlyCollection<Guid>>(x => x.SequenceEqual(ids)), fonte.Token);
    }
}
