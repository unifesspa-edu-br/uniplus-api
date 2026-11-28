namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using AwesomeAssertions;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

/// <summary>
/// Mais de uma retificação sobre o mesmo resultado preliminar, pelos endpoints no host real: o ciclo vigente se calcula sobre todas
/// as versões publicadas e na ordem real de registro, e duas publicações do novo preliminar ao mesmo tempo resultam em um só ato.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class CiclosSeguidosDoResultadoPreliminarEndpointTests
{
    private const string ProdutoJaPublicado = "uniplus.selecao.ato_do_processo.produto_ja_publicado";

    private readonly CascadingFixture _fixture;

    public CiclosSeguidosDoResultadoPreliminarEndpointTests(CascadingFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact(DisplayName = "A segunda retificação que não declara ciclo mantém o ciclo 2 aberto, e o novo preliminar é aceito no ciclo 2")]
    public async Task SegundaRetificacaoSemDeclarar_MantemOCicloDoisAberto()
    {
        ProcessoComCicloNovoAberto cenario = await ProcessoComCicloNovoAberto.CriarAsync(_fixture, nameof(SegundaRetificacaoSemDeclarar_MantemOCicloDoisAberto));

        await cenario.RetificarSemDeclararAsync("002/2026-R2");

        (await VersoesAsync(_fixture, cenario.Processo.ProcessoId)).Should().Be(3);
        (await cenario.ItemAsync(cenario.PreliminarDaFase)).Should()
            .BeEquivalentTo(new ItemPrevistoLido("ABERTO", 2, null, [cenario.PublicacaoDoCicloUm], true, null, null));
        Guid novo = await cenario.Processo.PublicarOItemAsync(cenario.PreliminarDaFase);
        (await cenario.AtosAsync()).Should().ContainEquivalentOf(new AtoLido(novo, 2, cenario.PublicacaoDoCicloUm));
    }

    [Fact(DisplayName = "Duas retificações que declaram o mesmo preliminar antes de ele sair abrem um só ciclo novo")]
    public async Task DuasDeclaracoesAntesDaPublicacao_AbremUmSoCiclo()
    {
        ProcessoComCicloNovoAberto cenario = await ProcessoComCicloNovoAberto.CriarAsync(_fixture, nameof(DuasDeclaracoesAntesDaPublicacao_AbremUmSoCiclo));

        await cenario.RetificarDeclarandoOCicloNovoAsync("002/2026-R2");

        (await cenario.ItemAsync(cenario.PreliminarDaFase)).Ciclo.Should().Be(2);
        Guid novo = await cenario.Processo.PublicarOItemAsync(cenario.PreliminarDaFase);
        (await cenario.AtosAsync()).Should().ContainEquivalentOf(new AtoLido(novo, 2, cenario.PublicacaoDoCicloUm));
    }

    [Fact(DisplayName = "A declaração feita depois de o ciclo 2 sair abre o ciclo 3, ligado à publicação do ciclo 2")]
    public async Task DeclaracaoDepoisDoCicloDoisPublicado_AbreOCicloTres()
    {
        ProcessoComCicloNovoAberto cenario = await ProcessoComCicloNovoAberto.CriarAsync(_fixture, nameof(DeclaracaoDepoisDoCicloDoisPublicado_AbreOCicloTres));
        Guid cicloDois = await cenario.Processo.PublicarOItemAsync(cenario.PreliminarDaFase);

        await cenario.RetificarDeclarandoOCicloNovoAsync("002/2026-R2");

        (await cenario.ItemAsync(cenario.PreliminarDaFase)).Should()
            .BeEquivalentTo(
                new ItemPrevistoLido("ABERTO", 3, null, [cenario.PublicacaoDoCicloUm, cicloDois], true, null, null),
                static opcoes => opcoes.WithStrictOrdering());
        Guid cicloTres = await cenario.Processo.PublicarOItemAsync(cenario.PreliminarDaFase);
        (await cenario.AtosAsync()).Should().ContainEquivalentOf(new AtoLido(cicloTres, 3, cicloDois));
    }

    [Fact(DisplayName = "Duas publicações do novo preliminar ao mesmo tempo: uma é aceita, a outra recusada como já publicada, e só um ato original do ciclo 2 fica gravado")]
    public async Task DuasPublicacoesDoNovoPreliminarAoMesmoTempo_UmaVence()
    {
        ProcessoComCicloNovoAberto cenario = await ProcessoComCicloNovoAberto.CriarAsync(_fixture, nameof(DuasPublicacoesDoNovoPreliminarAoMesmoTempo_UmaVence));

        HttpResponseMessage[] respostas = await Task.WhenAll(
            cenario.PublicarAsync(cenario.PreliminarDaFase), cenario.PublicarAsync(cenario.PreliminarDaFase));

        await PublicarAtoAvulsoEndpointTests.ExigirUmaAceitaEUmaRecusadaAsync(respostas, ProdutoJaPublicado);
        (await cenario.ContarOriginaisDoCicloAsync(cenario.PreliminarDaFase, 2)).Should().Be(1);
        (await cenario.ItemAsync(cenario.PreliminarDaFase)).PublicacoesAnteriores.Should().Equal(cenario.PublicacaoDoCicloUm);
    }
}
