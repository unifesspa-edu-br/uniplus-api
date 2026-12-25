namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.IndicacaoDaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Queries.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class TotalDasConvocacoesDaAnaliseTests
{
    private const string Ppi = "LB_PPI";
    private const string Pcd = "LI_PCD";
    private readonly CenarioDaIndicacao _cenario = new();
    private readonly BancaDaEtapa _primeira;
    private readonly BancaDaEtapa _segunda;

    public TotalDasConvocacoesDaAnaliseTests()
    {
        _primeira = _cenario.Banca("a", TipoDeBanca.AnaliseDocumental, Ppi, Pcd);
        _segunda = _cenario.Banca("b", TipoDeBanca.AnaliseDocumental, Ppi, Pcd);
    }

    [Fact(DisplayName = "Sem o pedido não há total")]
    public async Task Listar_SemTotal_NaoInforma()
    {
        _cenario.ComEtapas(CenarioDaIndicacao.Etapa(1, _primeira, _segunda));
        TresQueEnviaram();

        (await _cenario.ListarAsync(_primeira.Id, limite: 1)).Value!.Total.Should().BeNull();
    }

    [Fact(DisplayName = "O total soma todas as páginas, deixa de fora quem não passa pela análise e só registra o acesso de quem a página mostra")]
    public async Task Listar_EmPaginas_TotalContaSoQuemPassa()
    {
        _cenario.ComEtapas(CenarioDaIndicacao.EtapaDe(1, BancasDaChamadaDeTeste.Convocado(Ppi), _primeira, _segunda));
        TresQueEnviaram();
        _cenario.QueEnviou(Pcd);

        PaginaDeConvocacoesDaAnalise primeira = (await _cenario.ListarAsync(_primeira.Id, limite: 2, incluirTotal: true)).Value!;
        PaginaDeConvocacoesDaAnalise segunda =
            (await _cenario.ListarAsync(_primeira.Id, limite: 2, primeira.Proximo, incluirTotal: true)).Value!;

        new[] { primeira.Total, segunda.Total }.Should().Equal(3, 3);
        (primeira.Itens.Count + segunda.Itens.Count).Should().Be(3);
        _cenario.Verificador.ReceivedCalls()
            .Where(static chamada => chamada.GetMethodInfo().Name == nameof(IVerificadorDeAcesso.RegistrarParaCadaAsync))
            .Sum(static chamada => ((IReadOnlyCollection<Guid>)chamada.GetArguments()[2]!).Count).Should().Be(3);
    }

    [Theory(DisplayName = "O total conta quem espera e quem tem um dado faltando na inscrição, em qualquer modo")]
    [InlineData(FormaDeEncaminhamento.Manual)]
    [InlineData(FormaDeEncaminhamento.Automatica)]
    public async Task Listar_DadoAusente_ContaNoTotal(FormaDeEncaminhamento modo)
    {
        _cenario.ComEtapas(_cenario.EtapaPorCorOuRaca(1, _primeira, _segunda));
        _cenario.ComModo(modo);
        foreach (string? cor in new[] { null, "PARDA", "BRANCA" }) _cenario.QueRespondeu(Ppi, cor);

        (await _cenario.ListarAsync(_primeira.Id, limite: 1, incluirTotal: true)).Value!.Total.Should().Be(2);
    }

    [Fact(DisplayName = "Com uma só banca no modo manual, a pessoa conta no total")]
    public async Task Listar_UmaSoBancaManual_ContaNoTotal()
    {
        _cenario.ComEtapas(CenarioDaIndicacao.Etapa(1, _primeira));
        _cenario.QueEnviou(Ppi);

        (await _cenario.ListarAsync(_primeira.Id, incluirTotal: true)).Value!.Total.Should().Be(1);
    }

    [Fact(DisplayName = "O texto da página não traz o total")]
    public void ToString_Pagina_NaoTrazOTotal() =>
        new PaginaDeConvocacoesDaAnalise([], null, null, 3).ToString().Should().Be(nameof(PaginaDeConvocacoesDaAnalise));

    private void TresQueEnviaram()
    {
        foreach (int _ in Enumerable.Range(0, 3)) _cenario.QueEnviou(Ppi);
    }
}
