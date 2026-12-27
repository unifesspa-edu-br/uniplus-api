namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ManifestacoesDeInteresse;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;

public sealed class ConsultaDaManifestacaoParaChamadaTests
{
    [Theory]
    [InlineData(null, 2)]
    [InlineData(ManifestacaoDeInteresse.UmaVez, 1)]
    public async Task Consultar_SemExigenciaOuPrimeiraChamada_NaoExcluiNemAvisa(ManifestacaoDeInteresse? declaracao, int chamada)
    {
        CenarioDaManifestacaoDoCandidato cenario = new(declaracao);
        cenario.ComPrazo(1, -3, -2);
        ResultadoDaManifestacaoParaChamada resultado = await Consultar(cenario, chamada);
        resultado.InscricoesForaDaDisputa.Should().BeEmpty();
        resultado.PrazoNaoRegistrado.Should().BeFalse();
        await cenario.Confirmacoes.DidNotReceiveWithAnyArgs().ListarDasInscricoesAsync(default, default!, default);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task Consultar_PrazoAbertoOuNoFim_NaoExclui(int fim)
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        cenario.ComPrazo(1, -2, fim);
        ResultadoDaManifestacaoParaChamada resultado = await Consultar(cenario);
        resultado.InscricoesForaDaDisputa.Should().BeEmpty();
        resultado.PrazoNaoRegistrado.Should().BeFalse();
        await cenario.Confirmacoes.DidNotReceiveWithAnyArgs().ListarDasInscricoesAsync(default, default!, default);
    }

    [Theory]
    [InlineData(ManifestacaoDeInteresse.UmaVez)]
    [InlineData(ManifestacaoDeInteresse.ConfirmaACadaChamada)]
    public async Task Consultar_SemPrazoAnterior_AvisaSemExcluir(ManifestacaoDeInteresse declaracao)
    {
        CenarioDaManifestacaoDoCandidato cenario = new(declaracao);
        ResultadoDaManifestacaoParaChamada resultado = await Consultar(cenario);
        resultado.InscricoesForaDaDisputa.Should().BeEmpty();
        resultado.PrazoNaoRegistrado.Should().BeTrue();
        await cenario.Confirmacoes.DidNotReceiveWithAnyArgs().ListarDasInscricoesAsync(default, default!, default);
    }

    [Fact]
    public async Task Consultar_VariasInscricoes_LeConfirmacoesUmaVez()
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        PrazoDaManifestacaoDeInteresse prazo = cenario.ComPrazo(1, -3, -2);
        Guid confirmada = cenario.Inscricao.Id;
        cenario.JaConfirmada(prazo);
        Guid convocada = Guid.NewGuid();
        Guid semConfirmacao = Guid.NewGuid();
        Guid[] inscricoes = [confirmada, convocada, semConfirmacao, semConfirmacao];
        ResultadoDaManifestacaoParaChamada resultado = await cenario.ConsultaParaChamada.ConsultarAsync(
            cenario.ProcessoId, 2, CenarioDaManifestacaoDoCandidato.Agora, inscricoes, [convocada]);
        resultado.InscricoesForaDaDisputa.Should().BeEquivalentTo([semConfirmacao]);
        await cenario.Confirmacoes.Received(1).ListarDasInscricoesAsync(cenario.ProcessoId, inscricoes, Arg.Any<CancellationToken>());
        await cenario.Confirmacoes.DidNotReceiveWithAnyArgs().ListarDaInscricaoAsync(default, default);
    }

    [Fact]
    public async Task Consultar_SemInscricoes_NaoLeConfirmacoes()
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        cenario.ComPrazo(1, -3, -2);
        ResultadoDaManifestacaoParaChamada resultado = await cenario.ConsultaParaChamada.ConsultarAsync(
            cenario.ProcessoId, 2, CenarioDaManifestacaoDoCandidato.Agora, [], []);
        resultado.InscricoesForaDaDisputa.Should().BeEmpty();
        await cenario.Confirmacoes.DidNotReceiveWithAnyArgs().ListarDasInscricoesAsync(default, default!, default);
    }

    [Fact]
    public async Task Consultar_UmaVezEncerradoSemConfirmacao_ExcluiExcetoConvocada()
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        cenario.ComPrazo(1, -3, -2);
        (await Consultar(cenario)).InscricoesForaDaDisputa.Should().Contain(cenario.Inscricao.Id);
        (await Consultar(cenario, convocada: true)).InscricoesForaDaDisputa.Should().BeEmpty();
    }

    [Fact]
    public async Task Consultar_UmaVezConfirmadaAntesDoFim_NaoExclui()
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        cenario.JaConfirmada(cenario.ComPrazo(1, -3, -2));
        (await Consultar(cenario)).InscricoesForaDaDisputa.Should().BeEmpty();
    }

    [Fact]
    public async Task Consultar_ConfirmacaoPosteriorAoFim_NaoRestaura()
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        cenario.ComPrazo(1, -6, -5);
        cenario.JaConfirmada(cenario.ComPrazo(2, -3, -2));
        (await Consultar(cenario, 3)).InscricoesForaDaDisputa.Should().Contain(cenario.Inscricao.Id);
    }

    [Fact]
    public async Task Consultar_FimAdiadoConsideraConfirmacaoAnteriorAoNovoFim_NaoExclui()
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        PrazoDaManifestacaoDeInteresse primeiro = cenario.ComPrazo(1, -6, -5);
        cenario.JaConfirmada(cenario.ComPrazo(2, -3, -2));
        cenario.Adiar(primeiro, -1);
        (await Consultar(cenario, 3)).InscricoesForaDaDisputa.Should().BeEmpty();
    }

    [Fact]
    public async Task Consultar_CadaChamadaSemConfirmacao_ExcluiMesmoConvocada()
    {
        CenarioDaManifestacaoDoCandidato cenario = new(ManifestacaoDeInteresse.ConfirmaACadaChamada);
        cenario.ComPrazo(1, -6, -5);
        cenario.JaConfirmada(cenario.ComPrazo(2, -3, -2));
        (await Consultar(cenario, 3, true)).InscricoesForaDaDisputa.Should().Contain(cenario.Inscricao.Id);
    }

    [Fact]
    public async Task Consultar_CadaChamadaComConfirmacao_NaoExclui()
    {
        CenarioDaManifestacaoDoCandidato cenario = new(ManifestacaoDeInteresse.ConfirmaACadaChamada);
        cenario.JaConfirmada(cenario.ComPrazo(1, -3, -2));
        (await Consultar(cenario)).InscricoesForaDaDisputa.Should().BeEmpty();
    }

    [Fact]
    public async Task Consultar_PrazoAnteriorAoImediato_AvisoSegueDeclaracaoVigente()
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        cenario.ComPrazo(1, -3, -2);
        (await Consultar(cenario, 3)).PrazoNaoRegistrado.Should().BeFalse();
        cenario.Retificar(ManifestacaoDeInteresse.ConfirmaACadaChamada);
        (await Consultar(cenario, 3)).PrazoNaoRegistrado.Should().BeTrue();
    }

    [Fact]
    public async Task Consultar_VersaoDoPrazoDiferenteDaVigente_AplicaVersaoDoPrazo()
    {
        CenarioDaManifestacaoDoCandidato cenario = new(ManifestacaoDeInteresse.ConfirmaACadaChamada);
        cenario.ComPrazo(1, -3, -2);
        cenario.Retificar(ManifestacaoDeInteresse.UmaVez);
        (await Consultar(cenario, convocada: true)).InscricoesForaDaDisputa.Should().Contain(cenario.Inscricao.Id);
    }

    [Fact]
    public async Task Consultar_VersaoDoPrazoSemManifestacao_NaoExclui()
    {
        CenarioDaManifestacaoDoCandidato cenario = new(null);
        cenario.ComPrazo(1, -3, -2);
        cenario.Retificar(ManifestacaoDeInteresse.UmaVez);
        (await Consultar(cenario)).InscricoesForaDaDisputa.Should().BeEmpty();
    }

    [Fact]
    public async Task Consultar_ConfirmacaoDeOutraChamadaAntesDoFim_NaoExcluiPorUmaVez()
    {
        CenarioDaManifestacaoDoCandidato cenario = new();
        cenario.JaConfirmada(cenario.ComPrazo(1, -6, -5));
        cenario.ComPrazo(2, -3, -2);
        (await Consultar(cenario, 3)).InscricoesForaDaDisputa.Should().BeEmpty();
    }

    private static Task<ResultadoDaManifestacaoParaChamada> Consultar(CenarioDaManifestacaoDoCandidato cenario, int chamada = 2, bool convocada = false) =>
        cenario.ConsultaParaChamada.ConsultarAsync(cenario.ProcessoId, chamada, CenarioDaManifestacaoDoCandidato.Agora,
            [cenario.Inscricao.Id], convocada ? [cenario.Inscricao.Id] : []);
}
