namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DecisaoDaHomologacao;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class AlcanceDaBancaNasInscricoesTests
{
    private readonly IComprovanteDaInscricaoRepository _comprovantes = Substitute.For<IComprovanteDaInscricaoRepository>();
    private readonly Guid _inscricao = Guid.NewGuid();
    private static FiltroDeModalidades Filtro => new(true, ["AC"]);

    [Fact]
    public void Alcanca_ModalidadeDeclaradaCorrespondente_RetornaVerdadeiro()
    {
        Dictionary<Guid, CodigosDeModalidadeDaInscricao> modalidades = new() { [_inscricao] = new(["AC"], []) };
        AlcanceDaBancaNasInscricoes.Alcanca(Filtro, modalidades, _inscricao).Should().BeTrue();
    }

    [Fact]
    public void Alcanca_ModalidadeDeclaradaDiferente_RetornaFalso()
    {
        Dictionary<Guid, CodigosDeModalidadeDaInscricao> modalidades = new() { [_inscricao] = new(["OUTRA"], []) };
        AlcanceDaBancaNasInscricoes.Alcanca(Filtro, modalidades, _inscricao).Should().BeFalse();
    }

    [Fact]
    public async Task ModalidadesAsync_FiltroNaoDeclarado_NaoConsultaComprovantes()
    {
        await new AlcanceDaBancaNasInscricoes(_comprovantes).ModalidadesAsync(FiltroDeModalidades.Ausente, [_inscricao], CancellationToken.None);
        await _comprovantes.DidNotReceive().ObterModalidadesDoComprovanteMaisRecenteAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ModalidadesAsync_FiltroDeclarado_ConsultaComprovanteMaisRecente()
    {
        await new AlcanceDaBancaNasInscricoes(_comprovantes).ModalidadesAsync(Filtro, [_inscricao], CancellationToken.None);
        await _comprovantes.Received(1).ObterModalidadesDoComprovanteMaisRecenteAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(_inscricao)), CancellationToken.None);
    }

    [Fact]
    public void Alcanca_FiltroNaoDeclarado_RetornaVerdadeiro()
    {
        AlcanceDaBancaNasInscricoes.Alcanca(FiltroDeModalidades.Ausente, new Dictionary<Guid, CodigosDeModalidadeDaInscricao>(), _inscricao).Should().BeTrue();
    }

    [Fact]
    public void Alcanca_SemComprovante_RetornaFalso()
    {
        AlcanceDaBancaNasInscricoes.Alcanca(Filtro, new Dictionary<Guid, CodigosDeModalidadeDaInscricao>(), _inscricao).Should().BeFalse();
    }

    [Fact]
    public async Task FiltroDa_BancaAusente_RetornaNulo()
    {
        CenarioDaConferenciaDoAto cenario = new();
        await cenario.PrepararAsync();
        CondicoesDoAto condicoes = await cenario.ConferirAsync(Guid.NewGuid());
        AlcanceDaBancaNasInscricoes.FiltroDa(condicoes.Versao, cenario.Ato).Should().BeNull();
    }
}
