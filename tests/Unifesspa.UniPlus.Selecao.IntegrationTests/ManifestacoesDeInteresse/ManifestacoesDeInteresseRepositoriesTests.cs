namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ManifestacoesDeInteresse;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using static CenarioDaManifestacaoDeInteresse;

[Trait("Category", "Integration")]
public sealed class ManifestacoesDeInteresseRepositoriesTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact(DisplayName = "O prazo vigente da chamada é o que nenhum outro substituiu, e a chamada sem prazo não tem vigente")]
    public async Task ObterVigenteAsync_PrazoAdiadoDuasVezes_DevolveOUltimo()
    {
        await using CenarioDaManifestacaoDeInteresse cenario = await CenarioDaManifestacaoDeInteresse.CriarAsync(fixture);
        PrazoDaManifestacaoDeInteresse ultimo = await cenario.AdiarAsync(await cenario.AdiarAsync(await cenario.DefinirPrazoAsync(1), 1), 2);
        PrazosDaManifestacaoDeInteresseRepository prazos = new(cenario.Contexto);

        PrazoDaManifestacaoDeInteresse? vigente = await prazos.ObterVigenteAsync(cenario.ProcessoId, Chamada(1));

        vigente.Should().BeEquivalentTo(ultimo);
        (await prazos.ObterVigenteAsync(cenario.ProcessoId, Chamada(2))).Should().BeNull();
    }

    [Fact(DisplayName = "Os prazos vigentes do processo vêm um por chamada, na ordem das chamadas, sem os de outro processo")]
    public async Task ListarVigentesAsync_UmPorChamada()
    {
        await using CenarioDaManifestacaoDeInteresse outro = await CenarioDaManifestacaoDeInteresse.CriarAsync(fixture);
        await outro.DefinirPrazoAsync(1);
        await using CenarioDaManifestacaoDeInteresse cenario = await CenarioDaManifestacaoDeInteresse.CriarAsync(fixture);
        PrazoDaManifestacaoDeInteresse segundo = await cenario.DefinirPrazoAsync(2);
        PrazoDaManifestacaoDeInteresse primeiro = await cenario.AdiarAsync(await cenario.DefinirPrazoAsync(1), 1);

        IReadOnlyList<PrazoDaManifestacaoDeInteresse> vigentes =
            await new PrazosDaManifestacaoDeInteresseRepository(cenario.Contexto).ListarVigentesAsync(cenario.ProcessoId);

        vigentes.Select(static prazo => prazo.Id).Should().Equal(primeiro.Id, segundo.Id);
    }

    [Fact(DisplayName = "A confirmação da inscrição é achada só na chamada em que foi feita, e continua com o prazo que usou depois do adiamento")]
    public async Task ObterAsync_AchaSoNaChamadaDaConfirmacao()
    {
        await using CenarioDaManifestacaoDeInteresse cenario = await CenarioDaManifestacaoDeInteresse.CriarAsync(fixture);
        PrazoDaManifestacaoDeInteresse prazo = await cenario.DefinirPrazoAsync(1);
        ManifestacaoDeInteresseRecebida gravada = await cenario.ConfirmarAsync(prazo);
        await cenario.AdiarAsync(prazo, 1);
        ManifestacoesDeInteresseRepository confirmacoes = new(cenario.Contexto);

        (await confirmacoes.ObterAsync(gravada.InscricaoId, Chamada(1))).Should().BeEquivalentTo(gravada);
        (await confirmacoes.ObterAsync(gravada.InscricaoId, Chamada(2))).Should().BeNull();
    }

    [Fact(DisplayName = "As confirmações da inscrição vêm todas, de qualquer chamada, sem as de outra inscrição")]
    public async Task ListarDaInscricaoAsync_SoAsDela()
    {
        await using CenarioDaManifestacaoDeInteresse cenario = await CenarioDaManifestacaoDeInteresse.CriarAsync(fixture);
        PrazoDaManifestacaoDeInteresse primeiro = await cenario.DefinirPrazoAsync(1);
        ManifestacaoDeInteresseRecebida daPrimeira = await cenario.ConfirmarAsync(primeiro);
        ManifestacaoDeInteresseRecebida daSegunda = await cenario.ConfirmarDeNovoAsync(await cenario.DefinirPrazoAsync(2), daPrimeira.InscricaoId);
        await cenario.ConfirmarAsync(primeiro);

        IReadOnlyList<ManifestacaoDeInteresseRecebida> dela =
            await new ManifestacoesDeInteresseRepository(cenario.Contexto).ListarDaInscricaoAsync(daPrimeira.InscricaoId);

        dela.Select(static confirmacao => confirmacao.Id).Should().BeEquivalentTo([daPrimeira.Id, daSegunda.Id]);
        cenario.Contexto.ChangeTracker.Entries().Should().BeEmpty();
    }

    [Fact]
    public async Task ListarDasInscricoesAsync_FiltraProcessoEInscricoes()
    {
        await using CenarioDaManifestacaoDeInteresse outro = await CenarioDaManifestacaoDeInteresse.CriarAsync(fixture);
        ManifestacaoDeInteresseRecebida deOutro = await outro.ConfirmarAsync(await outro.DefinirPrazoAsync(1));
        await using CenarioDaManifestacaoDeInteresse cenario = await CenarioDaManifestacaoDeInteresse.CriarAsync(fixture);
        PrazoDaManifestacaoDeInteresse prazo = await cenario.DefinirPrazoAsync(1);
        ManifestacaoDeInteresseRecebida primeira = await cenario.ConfirmarAsync(prazo);
        ManifestacaoDeInteresseRecebida segunda = await cenario.ConfirmarAsync(prazo);
        ManifestacaoDeInteresseRecebida repetida = await cenario.ConfirmarDeNovoAsync(await cenario.DefinirPrazoAsync(2), primeira.InscricaoId);
        await cenario.ConfirmarAsync(prazo);
        IReadOnlyList<ManifestacaoDeInteresseRecebida> lidas = await new ManifestacoesDeInteresseRepository(cenario.Contexto)
            .ListarDasInscricoesAsync(cenario.ProcessoId, [primeira.InscricaoId, segunda.InscricaoId, deOutro.InscricaoId]);
        lidas.Select(m => m.Id).Should().BeEquivalentTo([primeira.Id, segunda.Id, repetida.Id]);
        cenario.Contexto.ChangeTracker.Entries().Should().BeEmpty();
    }

    [Fact]
    public async Task ListarDasInscricoesAsync_SemInscricoes_DevolveListaVazia()
    {
        await using CenarioDaManifestacaoDeInteresse cenario = await CenarioDaManifestacaoDeInteresse.CriarAsync(fixture);
        (await new ManifestacoesDeInteresseRepository(cenario.Contexto).ListarDasInscricoesAsync(cenario.ProcessoId, []))
            .Should().BeEmpty();
    }

    [Fact(DisplayName = "A lista da chamada vai e volta entre as páginas, sem confirmação de outra chamada")]
    public async Task ListarDaChamadaAsync_PaginaNosDoisSentidos()
    {
        await using CenarioDaManifestacaoDeInteresse cenario = await CenarioDaManifestacaoDeInteresse.CriarAsync(fixture);
        Guid[] esperadas = await PrepararTresConfirmacoesAsync(cenario);

        Pagina primeira = await ListarAsync(cenario, null, PaginationDirection.Next);
        Pagina segunda = await ListarAsync(cenario, primeira.Proximo, PaginationDirection.Next);
        Pagina volta = await ListarAsync(cenario, segunda.Anterior, PaginationDirection.Prev);

        primeira.Ids.Should().Equal(esperadas[..2]);
        segunda.Ids.Should().Equal(esperadas[2..]);
        volta.Ids.Should().Equal(esperadas[..2]);
        primeira.Anterior.Should().BeNull();
        segunda.Proximo.Should().BeNull();
    }

    [Fact(DisplayName = "A inscrição cancelada depois de confirmar o interesse sai da lista da chamada, e a confirmação continua gravada")]
    public async Task ListarDaChamadaAsync_InscricaoCancelada_FicaForaDaLista()
    {
        await using CenarioDaManifestacaoDeInteresse cenario = await CenarioDaManifestacaoDeInteresse.CriarAsync(fixture);
        PrazoDaManifestacaoDeInteresse prazo = await cenario.DefinirPrazoAsync(1);
        ManifestacaoDeInteresseRecebida mantida = await cenario.ConfirmarAsync(prazo);
        ManifestacaoDeInteresseRecebida cancelada = await cenario.ConfirmarAsync(prazo);
        await cenario.CancelarInscricaoAsync(cancelada.InscricaoId);

        Pagina pagina = await ListarAsync(cenario, null, PaginationDirection.Next);

        pagina.Ids.Should().Equal(mantida.Id);
        pagina.Proximo.Should().BeNull();
        ManifestacoesDeInteresseRepository confirmacoes = new(cenario.Contexto);
        (await confirmacoes.ObterAsync(cancelada.InscricaoId, Chamada(1))).Should().NotBeNull();
    }

    private static async Task<Pagina> ListarAsync(
        CenarioDaManifestacaoDeInteresse cenario, (string SortKey, Guid Id)? depoisDe, PaginationDirection sentido)
    {
        (IReadOnlyList<ManifestacaoDeInteresseRecebida> itens, (string SortKey, Guid Id)? anterior, (string SortKey, Guid Id)? proximo) =
            await new ManifestacoesDeInteresseRepository(cenario.Contexto).ListarDaChamadaAsync(
                cenario.ProcessoId, Chamada(1), depoisDe?.SortKey, depoisDe?.Id, 2, sentido);
        return new([.. itens.Select(static item => item.Id)], anterior, proximo);
    }

    private static async Task<Guid[]> PrepararTresConfirmacoesAsync(CenarioDaManifestacaoDeInteresse cenario)
    {
        await cenario.ConfirmarAsync(await cenario.DefinirPrazoAsync(2));
        PrazoDaManifestacaoDeInteresse prazo = await cenario.DefinirPrazoAsync(1);
        Guid[] confirmadas =
        [
            (await cenario.ConfirmarAsync(prazo)).Id,
            (await cenario.ConfirmarAsync(prazo)).Id,
            (await cenario.ConfirmarAsync(prazo)).Id,
        ];
        return [.. confirmadas.Order()];
    }

    private sealed record Pagina(Guid[] Ids, (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo);
}
