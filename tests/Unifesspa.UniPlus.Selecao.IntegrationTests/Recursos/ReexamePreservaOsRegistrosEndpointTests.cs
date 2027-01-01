namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

/// <summary>O que o reexame concluído preserva: os registros do parecer, da avaliação, do resultado e dos documentos.</summary>
[Collection(CascadingCollection.Name)]
public sealed class ReexamePreservaOsRegistrosEndpointTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Reexame_Concluido_MantemParecerItensAvaliacaoResultadoApresentacoesEArquivos()
    {
        await using ResultadoIndeferidoNaAnaliseDeTeste cenario = await ResultadoIndeferidoNaAnaliseDeTeste.CriarAsync(fixture);
        await cenario.RecorrerAntesDoReexameAsync();
        Registros antes = await RegistrosAsync(cenario);
        await cenario.ConcluirOReexameAsync();

        Registros depois = await RegistrosAsync(cenario);

        ConferirPreservado(antes, depois);
    }

    private async Task<Registros> RegistrosAsync(ResultadoIndeferidoNaAnaliseDeTeste cenario)
    {
        await using MonolitoDbContext banco = AssuncaoPelaRotaDeTeste.CriarContexto(fixture);
        Guid avaliacaoId = cenario.AvaliacaoId;
        List<ParecerDaBanca> pareceres = await banco.PareceresDaBanca.AsNoTracking().Where(p => p.AvaliacaoId == avaliacaoId).ToListAsync();
        Guid[] parecerIds = [.. pareceres.Select(static p => p.Id)];
        Guid banca = cenario.Leitura.Cenario.Banca.BancaId;
        return new Registros(pareceres,
            await banco.ItensDoParecer.AsNoTracking().Where(i => parecerIds.Contains(i.ParecerId)).ToListAsync(),
            await banco.AvaliacoesDaConvocacao.AsNoTracking().SingleAsync(a => a.Id == avaliacaoId),
            await banco.ResultadosDasAvaliacoes.AsNoTracking().Where(r => r.AvaliacaoId == avaliacaoId).ToListAsync(),
            await banco.ApresentacoesDeDocumento.AsNoTracking().Where(a => a.InscricaoId == cenario.InscricaoId).ToListAsync(),
            await banco.ArquivosDaApresentacao.AsNoTracking().Where(a => a.InscricaoId == cenario.InscricaoId).ToListAsync(),
            await banco.ReexamesDeDocumento.AsNoTracking().Where(r => r.BancaId == banca).ToListAsync());
    }

    // Duas listas vazias também são iguais, por isso cada registro precisa existir antes do reexame.
    private static void ConferirPreservado(Registros antes, Registros depois)
    {
        antes.Pareceres.Should().NotBeEmpty();
        antes.Itens.Should().NotBeEmpty();
        antes.Resultados.Should().NotBeEmpty();
        antes.Apresentacoes.Should().NotBeEmpty();
        antes.Arquivos.Should().NotBeEmpty();
        antes.Reexames.Should().BeEmpty();
        depois.Reexames.Should().ContainSingle();
        depois.Pareceres.Should().BeEquivalentTo(antes.Pareceres);
        depois.Itens.Should().BeEquivalentTo(antes.Itens);
        depois.Avaliacao.Should().BeEquivalentTo(antes.Avaliacao);
        depois.Resultados.Should().BeEquivalentTo(antes.Resultados);
        depois.Apresentacoes.Should().BeEquivalentTo(antes.Apresentacoes);
        depois.Arquivos.Should().BeEquivalentTo(antes.Arquivos);
    }

    private sealed record Registros(
        IReadOnlyList<ParecerDaBanca> Pareceres, IReadOnlyList<ItemDoParecer> Itens, AvaliacaoDaConvocacao Avaliacao,
        IReadOnlyList<ResultadoDaAvaliacao> Resultados, IReadOnlyList<ApresentacaoDeDocumento> Apresentacoes,
        IReadOnlyList<ArquivoDaApresentacao> Arquivos, IReadOnlyList<ReexameDeDocumento> Reexames);
}
