namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PublicacaoPeloEndpointDeTeste;

/// <summary>
/// A publicação reconfere e recopia o conjunto básico no formulário de inscrição sem trocar a identidade do que já existe: o item básico
/// e o do autor mantêm o Id depois de publicar com o conjunto antigo, e o formulário já igual ao código não é tocado.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class IdentidadesDoConjuntoBasicoNaPublicacaoEndpointTests(CascadingFixture fixture)
{
    private const string DadoComExibicaoAlterada = "NOME_PAI";
    private const string DadoDoAutor = "BAIXA_RENDA";

    [Fact(DisplayName = "Publicar com o conjunto antigo mantém o Id do item básico e do item do autor e devolve ao item a regra do código")]
    public async Task Publicar_ConjuntoAntigo_MantemOsIdsEReporARegraDoCodigo()
    {
        await TiposDeAtoSeeder.SemearAsync(fixture.Factory.Services);
        await AprovarOCatalogoAsync();
        Dictionary<string, Guid> antes = [];
        (Guid processoId, Guid documentoId) = await SemearAsync(opcoes => opcoes with { Complementar = processo => ComConjuntoAntigo(processo, antes) });
        using HttpClient client = fixture.Factory.CreateClient();

        using HttpResponseMessage resposta = await PublicarAsync(client, processoId, documentoId);

        resposta.IsSuccessStatusCode.Should().BeTrue();
        ConferirAsIdentidades(antes, await ItensDaInscricaoAsync(processoId));
    }

    private static void ConferirAsIdentidades(Dictionary<string, Guid> antes, IReadOnlyList<DadoColetado> depois)
    {
        antes.Should().ContainKey(DadoComExibicaoAlterada).And.ContainKey(DadoDoAutor);
        foreach ((string codigo, Guid id) in antes)
        {
            depois.Single(i => i.DadoCodigo == codigo).Id.Should().Be(id, $"o item '{codigo}' é o mesmo registro");
        }

        depois.Select(static i => i.DadoCodigo).Should().Contain(ConjuntoBasicoDaInscricao.Dados);
        DadoColetado basico = depois.Single(static i => i.DadoCodigo == DadoComExibicaoAlterada);
        DadoColetado doCodigo = DadoDoCodigo(DadoComExibicaoAlterada);
        basico.Obrigatoriedade.Should().Be(doCodigo.Obrigatoriedade);
        basico.Exibicao.Should().BeEquivalentTo(doCodigo.Exibicao, "as condições de exibição voltam às do código");
        depois.Count(static i => i.DadoCodigo == DadoDoAutor).Should().Be(1, "o item do autor não é apagado e recriado");
    }

    [Fact(DisplayName = "Publicar com o formulário já igual ao código não troca nem recria item: mesmo Id e mesmo conteúdo do conjunto")]
    public async Task Publicar_FormularioIgualAoCodigo_NaoTrocaNemRecriaItem()
    {
        await TiposDeAtoSeeder.SemearAsync(fixture.Factory.Services);
        (Guid processoId, Guid documentoId) = await SemearAsync(static opcoes => opcoes);
        IReadOnlyList<DadoColetado> antes = await ItensDaInscricaoAsync(processoId);
        using HttpClient client = fixture.Factory.CreateClient();

        using HttpResponseMessage resposta = await PublicarAsync(client, processoId, documentoId);

        resposta.IsSuccessStatusCode.Should().BeTrue();
        IReadOnlyList<DadoColetado> depois = await ItensDaInscricaoAsync(processoId);
        depois.Select(DoConjunto).Should().BeEquivalentTo(antes.Select(DoConjunto), "o conjunto não troca nem recria item, e o que ele define não muda");
    }

    // A cópia do catálogo (descrição, proteção, formato) é refeita a cada publicação e pode carimbar a data de alteração: não faz parte do conjunto.
    private static (Guid Id, string Dado, int Ordem, string? Pagina, string Rotulo, TipoDeCampo Tipo, Obrigatoriedade Obrigatoriedade, int Condicoes) DoConjunto(DadoColetado item) =>
        (item.Id, item.DadoCodigo, item.Ordem, item.PaginaCodigo, item.Rotulo, item.TipoDeCampo, item.Obrigatoriedade, item.Precondicoes.Count);

    private static DadoColetado DadoDoCodigo(string codigo) => FormularioDeTeste.DadosBasicos().Single(i => i.DadoCodigo == codigo);

    // O conjunto antigo: sem os dados de gênero, com a obrigatoriedade e a exibição de um item básico diferentes das do código, e um item do autor.
    private static void ComConjuntoAntigo(ProcessoSeletivo processo, Dictionary<string, Guid> antes)
    {
        DadoColetado doAutor = DadoColetadoDeTeste.Coletando(DadoDoAutor, ConjuntoBasicoDaInscricao.Itens.Count)
            .ComRotulo("Baixa renda").NaSecao(FormularioDeTeste.Secao).Construir();
        DadoColetado[] antigos = [.. FormularioDeTeste.DadosBasicosDeAntesDosDadosDeGenero().Select(Alterado)];
        processo.DefinirDadosColetados(PapelDoFormularioDeTeste.Inscricao, [.. antigos, doAutor]).IsSuccess.Should().BeTrue();
        foreach (DadoColetado item in processo.DadosColetados)
        {
            antes[item.DadoCodigo] = item.Id;
        }
    }

    private static DadoColetado Alterado(DadoColetado dado) => dado.DadoCodigo != DadoComExibicaoAlterada
        ? dado
        : DadoColetadoDeTeste.Como(dado)
            .ComObrigatoriedade(dado.Obrigatoriedade == Obrigatoriedade.Sempre ? Obrigatoriedade.Nunca : Obrigatoriedade.Sempre)
            .ExibidoQuando(dado.Exibicao is null ? ExibicaoDeTeste.Quando("NOME", Operador.Igual, "X") : null)
            .Construir();

    private async Task<(Guid ProcessoId, Guid DocumentoId)> SemearAsync(Func<OpcoesDoProcessoSeletivoPublicavel, OpcoesDoProcessoSeletivoPublicavel> ajustar)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(
            db, ajustar(new() { Nome = $"Identidades do conjunto {Guid.CreateVersion7()}" }));

        return (processo.Id, documento.Id);
    }

    private async Task AprovarOCatalogoAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().AprovarCatalogoAsync();
    }

    private async Task<IReadOnlyList<DadoColetado>> ItensDaInscricaoAsync(Guid processoId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        IProcessoSeletivoRepository repositorio = escopo.ServiceProvider.GetRequiredService<IProcessoSeletivoRepository>();
        ProcessoSeletivo processo = (await repositorio.ObterComConfiguracaoAsync(processoId))!;

        return [.. processo.DadosColetados];
    }
}
