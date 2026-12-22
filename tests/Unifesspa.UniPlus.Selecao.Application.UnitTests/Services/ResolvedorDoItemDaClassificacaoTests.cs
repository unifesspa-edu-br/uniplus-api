namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>A unidade que calcula e consulta a classificação é a da fase do item, na versão publicada vigente.</summary>
public sealed class ResolvedorDoItemDaClassificacaoTests
{
    private readonly CenarioDosProdutosPrevistos _cenario = new();
    private readonly ProdutoDaFase _daFase = ProdutoDaFase.Criar(CenarioDosProdutosPrevistos.Materia, PapelDaPublicacaoPrevista.Definitivo);
    private readonly ProdutoDaEtapa _daEtapa = ProdutoDaEtapa.Criar(CenarioDosProdutosPrevistos.OutraMateria, PapelDaPublicacaoPrevista.Definitivo);

    [Fact(DisplayName = "O item da fase e o da etapa levam à fase e à unidade delas, com a versão em que foram lidos")]
    public async Task ResolverAsync_ItemDaFaseOuDaEtapa_UnidadeDaFase()
    {
        FaseCronograma inscricao = Fase("INSCRICAO", 1, UnidadesDeTeste.Cga);
        FaseCronograma resultado = Fase("RESULTADO", 2, UnidadesDeTeste.Ceps, _daFase);
        _cenario.Cronograma([inscricao, resultado], [CenarioDosProdutosPrevistos.Etapa("Prova", "INSCRICAO", _daEtapa)]);
        Guid versao = (await _cenario.VigenteAsync()).VersaoConfiguracaoId;

        (await ResolverAsync(_daFase.Id)).Should().Be(new ItemDaClassificacao(_daFase.Id, versao, new UnidadeDaFase(resultado.Id, UnidadesDeTeste.Ceps.OrigemId)));
        (await ResolverAsync(_daEtapa.Id)).Should().Be(new ItemDaClassificacao(_daEtapa.Id, versao, new UnidadeDaFase(inscricao.Id, UnidadesDeTeste.Cga.OrigemId)));
    }

    [Fact(DisplayName = "Sem item, sem fase, sem unidade ou sem processo não há onde decidir o acesso")]
    public async Task ResolverAsync_SemLugar_Nulo()
    {
        _cenario.Cronograma([Fase("RESULTADO", 1, unidade: null, _daFase)], [CenarioDosProdutosPrevistos.Etapa("Prova", faseCodigo: null, _daEtapa)]);

        (await ResolverAsync(Guid.CreateVersion7())).Should().BeNull();
        (await ResolverAsync(_daFase.Id)).Should().BeNull();
        (await ResolverAsync(_daEtapa.Id)).Should().BeNull();
        (await Resolvedor().ResolverAsync(Guid.CreateVersion7(), _daFase.Id, CancellationToken.None)).Should().BeNull();
    }

    private ResolvedorDoItemDaClassificacao Resolvedor() =>
        new(new ConfiguracaoVigenteDoProcesso(_cenario.Processos, _cenario.Codecs), new RelogioFixo(CenarioDosProdutosPrevistos.Agora));

    private Task<ItemDaClassificacao?> ResolverAsync(Guid produtoId) => Resolvedor().ResolverAsync(_cenario.ProcessoId, produtoId, CancellationToken.None);

    private static FaseCronograma Fase(string codigo, int ordem, UnidadeResponsavelSnapshot? unidade, params ProdutoDaFase[] produtos) => FaseCronograma.Reidratar(
        ChaveLocal.Criar("fase").Value!, Guid.CreateVersion7(),
        OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), codigo, OrigemDataFase.NoEdital, agrupaEtapas: false,
            permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(ordem, CenarioDosProdutosPrevistos.Agora, CenarioDosProdutosPrevistos.Agora.AddDays(1), unidade),
        new PublicacoesDaFase(produtos, null), [], null);
}
